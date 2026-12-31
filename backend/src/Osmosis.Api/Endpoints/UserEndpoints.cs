using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Osmosis.Api.Audit;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;

namespace Osmosis.Api.Endpoints;

public static class UserEndpoints
{
    public static void MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/users");
        group.MapGet("/", ListAsync).RequireAuthorization(Permissions.UsersView);
        group.MapGet("/{id:guid}", GetAsync).WithName("GetUser").RequireAuthorization(Permissions.UsersView);
        group.MapPost("/", CreateAsync).RequireAuthorization(Permissions.UsersManage);
        group.MapPut("/{id:guid}", UpdateAsync).RequireAuthorization(Permissions.UsersManage);
        group.MapDelete("/{id:guid}", DeleteAsync).RequireAuthorization(Permissions.UsersManage);

        app.MapGet("/api/dashboard", DashboardAsync).RequireAuthorization(Permissions.DashboardView);
    }

    private static async Task<Ok<PagedResponse<UserResponse>>> ListAsync(
        AppDbContext db,
        CancellationToken ct,
        string? search = null,
        Guid? roleId = null,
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
        if (roleId is not null)
        {
            query = query.Where(u => u.RoleId == roleId);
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
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id, ct);
        return user is null ? TypedResults.NotFound() : TypedResults.Ok(UserResponse.From(user));
    }

    private static async Task<Results<CreatedAtRoute<UserResponse>, ValidationProblem, ProblemHttpResult>> CreateAsync(
        CreateUserRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        AuditLog audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        var role = await db.Roles.FindAsync([request.RoleId], ct);
        if (role is null)
        {
            return UnknownRole();
        }
        if (!principal.HoldsAll(role.EffectivePermissions))
        {
            return Problems.ExceedsOwnPermissions();
        }

        var user = new User
        {
            Email = User.NormalizeEmail(request.Email),
            Name = request.Name.Trim(),
            Role = role,
            IsActive = request.IsActive,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        audit.Add(AuditActions.UserCreated, user, $"role: {role.Name}");

        return await db.TrySaveUniqueAsync(ct)
            ? TypedResults.CreatedAtRoute(UserResponse.From(user), "GetUser", new { id = user.Id })
            : EmailTaken();
    }

    private static async Task<Results<Ok<UserResponse>, NotFound, ValidationProblem, ProblemHttpResult>> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        AuditLog audit,
        CancellationToken ct)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id, ct);
        if (user is null)
        {
            return TypedResults.NotFound();
        }

        var role = await db.Roles.FindAsync([request.RoleId], ct);
        if (role is null)
        {
            return UnknownRole();
        }
        if (!principal.HoldsAll(user.Role.EffectivePermissions) || !principal.HoldsAll(role.EffectivePermissions))
        {
            return Problems.ExceedsOwnPermissions();
        }

        var accessChanged = user.RoleId != role.Id || user.IsActive != request.IsActive;
        if (accessChanged && id == principal.GetUserId())
        {
            return Problems.Conflict("You cannot change your own role or status.");
        }

        var email = User.NormalizeEmail(request.Email);
        var name = request.Name.Trim();
        var changes = AuditLog.Describe(
            ("email", user.Email, email),
            ("name", user.Name, name),
            ("role", user.Role.Name, role.Name),
            ("active", user.IsActive ? "yes" : "no", request.IsActive ? "yes" : "no"));
        if (request.Password is not null)
        {
            changes = changes is null ? "password reset" : $"{changes}; password reset";
        }

        user.Email = email;
        user.Name = name;
        user.Role = role;
        user.IsActive = request.IsActive;
        if (request.Password is not null)
        {
            user.PasswordHash = hasher.HashPassword(user, request.Password);
        }
        if (accessChanged || request.Password is not null)
        {
            user.RevokeTokens();
        }
        if (changes is not null)
        {
            audit.Add(AuditActions.UserUpdated, user, changes);
        }

        return await db.TrySaveUniqueAsync(ct) ? TypedResults.Ok(UserResponse.From(user)) : EmailTaken();
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeleteAsync(
        Guid id, ClaimsPrincipal principal, AppDbContext db, AuditLog audit, CancellationToken ct)
    {
        if (id == principal.GetUserId())
        {
            return Problems.Conflict("You cannot delete your own account.");
        }

        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id, ct);
        if (user is null)
        {
            return TypedResults.NotFound();
        }
        if (!principal.HoldsAll(user.Role.EffectivePermissions))
        {
            return Problems.ExceedsOwnPermissions();
        }

        db.Users.Remove(user);
        audit.Add(AuditActions.UserDeleted, user);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return TypedResults.NotFound();
        }
        return TypedResults.NoContent();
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
            await users.CountAsync(u => u.RoleId == Role.AdminId, ct),
            await users.CountAsync(u => u.CreatedAt >= since, ct),
            [.. recent.Select(UserResponse.From)]));
    }

    private static ProblemHttpResult EmailTaken() => Problems.Conflict("Email is already in use.");

    private static ValidationProblem UnknownRole() => Problems.Invalid("RoleId", "Select an existing role.");
}
