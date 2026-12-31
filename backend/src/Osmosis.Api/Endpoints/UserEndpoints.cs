using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;

namespace Osmosis.Api.Endpoints;

public static class UserEndpoints
{
    private const int SqliteUniqueConstraint = 2067;

    public static void MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/users").RequireAuthorization(AuthSetup.AdminPolicy);
        group.MapGet("/", ListAsync);
        group.MapGet("/{id:guid}", GetAsync).WithName("GetUser");
        group.MapPost("/", CreateAsync);
        group.MapPut("/{id:guid}", UpdateAsync);
        group.MapDelete("/{id:guid}", DeleteAsync);

        app.MapGet("/api/dashboard", DashboardAsync).RequireAuthorization(AuthSetup.AdminPolicy);
    }

    private static async Task<Ok<PagedResponse<UserResponse>>> ListAsync(
        AppDbContext db,
        CancellationToken ct,
        string? search = null,
        UserRole? role = null,
        bool? isActive = null,
        [Range(1, 1_000_000)] int page = 1,
        [Range(1, 100)] int pageSize = 10)
    {
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(u => u.Email.Contains(term) || u.Name.ToLower().Contains(term));
        }
        if (role is not null)
        {
            query = query.Where(u => u.Role == role);
        }
        if (isActive is not null)
        {
            query = query.Where(u => u.IsActive == isActive);
        }

        var total = await query.CountAsync(ct);
        var users = await query
            .OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return TypedResults.Ok(new PagedResponse<UserResponse>(
            [.. users.Select(UserResponse.From)], total, page, pageSize));
    }

    private static async Task<Results<Ok<UserResponse>, NotFound>> GetAsync(
        Guid id, AppDbContext db, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([id], ct);
        return user is null ? TypedResults.NotFound() : TypedResults.Ok(UserResponse.From(user));
    }

    private static async Task<Results<CreatedAtRoute<UserResponse>, ProblemHttpResult>> CreateAsync(
        CreateUserRequest request,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        TimeProvider clock,
        CancellationToken ct)
    {
        var user = new User
        {
            Email = User.NormalizeEmail(request.Email),
            Name = request.Name.Trim(),
            Role = request.Role,
            IsActive = request.IsActive,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        db.Users.Add(user);

        return await TrySaveAsync(db, ct)
            ? TypedResults.CreatedAtRoute(UserResponse.From(user), "GetUser", new { id = user.Id })
            : EmailTaken();
    }

    private static async Task<Results<Ok<UserResponse>, NotFound, ProblemHttpResult>> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        CancellationToken ct)
    {
        var user = await db.Users.FindAsync([id], ct);
        if (user is null)
        {
            return TypedResults.NotFound();
        }

        var accessChanged = user.Role != request.Role || user.IsActive != request.IsActive;
        if (accessChanged && id == principal.GetUserId())
        {
            return Conflict("You cannot change your own role or status.");
        }

        user.Email = User.NormalizeEmail(request.Email);
        user.Name = request.Name.Trim();
        user.Role = request.Role;
        user.IsActive = request.IsActive;
        if (request.Password is not null)
        {
            user.PasswordHash = hasher.HashPassword(user, request.Password);
        }
        if (accessChanged || request.Password is not null)
        {
            user.RevokeTokens();
        }

        return await TrySaveAsync(db, ct) ? TypedResults.Ok(UserResponse.From(user)) : EmailTaken();
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeleteAsync(
        Guid id, ClaimsPrincipal principal, AppDbContext db, CancellationToken ct)
    {
        if (id == principal.GetUserId())
        {
            return Conflict("You cannot delete your own account.");
        }

        var deleted = await db.Users.Where(u => u.Id == id).ExecuteDeleteAsync(ct);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static async Task<Ok<DashboardResponse>> DashboardAsync(
        AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var since = clock.GetUtcNow().UtcDateTime.AddDays(-30);
        var users = db.Users.AsNoTracking();
        var recent = await users.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id).Take(5).ToListAsync(ct);

        return TypedResults.Ok(new DashboardResponse(
            await users.CountAsync(ct),
            await users.CountAsync(u => u.IsActive, ct),
            await users.CountAsync(u => u.Role == UserRole.Admin, ct),
            await users.CountAsync(u => u.CreatedAt >= since, ct),
            [.. recent.Select(UserResponse.From)]));
    }

    private static async Task<bool> TrySaveAsync(AppDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqliteException { SqliteExtendedErrorCode: SqliteUniqueConstraint })
        {
            return false;
        }
    }

    private static ProblemHttpResult EmailTaken() => Conflict("Email is already in use.");

    private static ProblemHttpResult Conflict(string title) =>
        TypedResults.Problem(title: title, statusCode: StatusCodes.Status409Conflict);
}
