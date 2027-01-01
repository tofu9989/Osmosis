using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Osmosis.Api.Audit;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;

namespace Osmosis.Api.Endpoints;

/// <summary>Stock changes only through movements, so the history always adds up to the quantity on hand.</summary>
public static class InventoryEndpoints
{
    public const int MaxQuantity = 1_000_000_000;

    private static readonly Expression<Func<Product, ProductResponse>> ToResponse = p => new ProductResponse(
        p.Id, p.Sku, p.Name, p.Unit, p.Quantity, p.MinimumQuantity, p.Quantity <= p.MinimumQuantity);

    public static void MapInventoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products").RequireAuthorization(Permissions.InventoryView);
        group.MapGet("/", ListAsync);
        group.MapGet("/{id:guid}", GetAsync);
        group.MapGet("/{id:guid}/movements", ListMovementsAsync);
        group.MapPost("/", CreateAsync).RequireAuthorization(Permissions.InventoryManage);
        group.MapPut("/{id:guid}", UpdateAsync).RequireAuthorization(Permissions.InventoryManage);
        group.MapDelete("/{id:guid}", DeleteAsync).RequireAuthorization(Permissions.InventoryManage);
        group.MapPost("/{id:guid}/movements", MoveAsync).RequireAuthorization(Permissions.InventoryManage);
    }

    private static async Task<Ok<PagedResponse<ProductResponse>>> ListAsync(
        AppDbContext db,
        CancellationToken ct,
        string? search = null,
        bool low = false,
        [Range(1, 1_000_000)] int page = 1,
        [Range(1, 100)] int pageSize = 20)
    {
        var query = db.Products.AsQueryable();
        if (low)
        {
            query = query.Where(p => p.Quantity <= p.MinimumQuantity);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(p => p.Name.ToLower().Contains(term) || p.Sku.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var products = await query
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(ToResponse)
            .ToListAsync(ct);
        return TypedResults.Ok(new PagedResponse<ProductResponse>(products, total, page, pageSize));
    }

    private static async Task<Results<Ok<ProductResponse>, NotFound>> GetAsync(Guid id, AppDbContext db, CancellationToken ct) =>
        await db.Products.Where(p => p.Id == id).Select(ToResponse).SingleOrDefaultAsync(ct) is { } product
            ? TypedResults.Ok(product)
            : TypedResults.NotFound();

    private static async Task<Ok<PagedResponse<StockMovementResponse>>> ListMovementsAsync(
        Guid id,
        AppDbContext db,
        CancellationToken ct,
        [Range(1, 1_000_000)] int page = 1,
        [Range(1, 100)] int pageSize = 20)
    {
        var query = db.StockMovements.Where(m => m.ProductId == id);
        var total = await query.CountAsync(ct);
        var movements = await query
            .OrderByDescending(m => m.At)
            .ThenByDescending(m => m.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new StockMovementResponse(m.Id, m.Change, m.BalanceAfter, m.Note, m.At, m.UserName, m.UserEmail))
            .ToListAsync(ct);
        return TypedResults.Ok(new PagedResponse<StockMovementResponse>(movements, total, page, pageSize));
    }

    private static async Task<Results<Created, ProblemHttpResult>> CreateAsync(
        ProductRequest request, AppDbContext db, AuditLog audit, CancellationToken ct)
    {
        var product = new Product { Sku = request.Sku.Trim(), Name = request.Name.Trim(), Unit = request.Unit.Trim() };
        product.MinimumQuantity = request.MinimumQuantity;
        db.Products.Add(product);
        audit.Add(AuditActions.ProductCreated, product.Id, product.Sku);
        return await db.TrySaveUniqueAsync(ct) ? TypedResults.Created() : SkuTaken();
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> UpdateAsync(
        Guid id, ProductRequest request, AppDbContext db, AuditLog audit, CancellationToken ct)
    {
        var product = await db.Products.FindAsync([id], ct);
        if (product is null)
        {
            return TypedResults.NotFound();
        }

        var changes = AuditLog.Describe(
            ("sku", product.Sku, request.Sku.Trim()),
            ("name", product.Name, request.Name.Trim()),
            ("unit", product.Unit, request.Unit.Trim()),
            ("minimum", $"{product.MinimumQuantity}", $"{request.MinimumQuantity}"));
        if (changes is null)
        {
            return TypedResults.NoContent();
        }
        product.Sku = request.Sku.Trim();
        product.Name = request.Name.Trim();
        product.Unit = request.Unit.Trim();
        product.MinimumQuantity = request.MinimumQuantity;
        audit.Add(AuditActions.ProductUpdated, id, product.Sku, changes);
        return await db.TrySaveUniqueAsync(ct) ? TypedResults.NoContent() : SkuTaken();
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeleteAsync(
        Guid id, AppDbContext db, AuditLog audit, CancellationToken ct)
    {
        var product = await db.Products.FindAsync([id], ct);
        if (product is null)
        {
            return TypedResults.NotFound();
        }
        if (await db.StockMovements.AnyAsync(m => m.ProductId == id, ct))
        {
            return Problems.Conflict("This product has stock history, so it cannot be deleted.");
        }
        db.Products.Remove(product);
        audit.Add(AuditActions.ProductDeleted, id, product.Sku);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem, ProblemHttpResult>> MoveAsync(
        Guid id,
        StockMovementRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        AuditLog audit,
        CompanyClock clock,
        CancellationToken ct)
    {
        if (request.Change == 0)
        {
            return Problems.Invalid("Change", "Enter a quantity above zero.");
        }
        var user = await db.CurrentUserAsync(principal, ct);

        // The check and the change are one statement, and its row lock holds until commit. Two people issuing the
        // last item therefore cannot both succeed, and each balance recorded is the one that movement produced.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var moved = await db.Products
            .Where(p => p.Id == id && p.Quantity >= -request.Change && p.Quantity <= MaxQuantity - request.Change)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.Quantity, p => p.Quantity + request.Change), ct);
        if (moved == 0)
        {
            return !await db.Products.AnyAsync(p => p.Id == id, ct)
                ? TypedResults.NotFound()
                : Problems.Conflict(request.Change < 0 ? "There is not enough stock." : "That is more stock than can be recorded.");
        }

        var product = await db.Products.Where(p => p.Id == id).Select(p => new { p.Sku, p.Quantity }).SingleAsync(ct);
        db.StockMovements.Add(new StockMovement
        {
            ProductId = id,
            Change = request.Change,
            BalanceAfter = product.Quantity,
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            At = clock.UtcNow,
            UserName = user.Name,
            UserId = user.Id,
            UserEmail = user.Email,
        });
        audit.Add(AuditActions.StockMoved, id, product.Sku, $"change: {request.Change}; balance: {product.Quantity}");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return TypedResults.NoContent();
    }

    private static ProblemHttpResult SkuTaken() => Problems.Conflict("A product with this SKU already exists.");
}
