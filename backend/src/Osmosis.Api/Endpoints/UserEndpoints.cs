using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using Osmosis.Api.Audit;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;
using Osmosis.Api.Email;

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
        group.MapPost("/{id:guid}/invite", InviteAsync).RequireAuthorization(Permissions.UsersManage);
        group.MapDelete("/{id:guid}", DeleteAsync).RequireAuthorization(Permissions.UsersManage);
    }

    private static async Task<Ok<PagedResponse<UserResponse>>> ListAsync(
        AppDbContext db,
        CancellationToken ct,
        string? search = null,
        Guid? roleId = null,
        Guid? departmentId = null,
        bool? isActive = null,
        [Range(1, 1_000_000)] int page = 1,
        [Range(1, 100)] int pageSize = 10)
    {
        var query = db.Users.AsNoTracking().Filter(search, roleId, departmentId, isActive);
        var total = await query.CountAsync(ct);
        var users = await query
            .OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return TypedResults.Ok(new PagedResponse<UserResponse>(
            [.. users.Select(UserResponse.From)], total, page, pageSize));
    }

    internal static IQueryable<User> Filter(
        this IQueryable<User> query, string? search, Guid? roleId, Guid? departmentId, bool? isActive)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(u => u.Email.Contains(term) || u.Name.ToLower().Contains(term));
        }
        if (roleId is not null)
        {
            query = query.Where(u => u.RoleId == roleId);
        }
        if (departmentId is not null)
        {
            query = query.Where(u => u.DepartmentId == departmentId);
        }
        if (isActive is not null)
        {
            query = query.Where(u => u.IsActive == isActive);
        }
        return query;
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
        AccountLinks links,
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
        var department = await db.Departments.FindAsync([request.DepartmentId], ct);
        if (department is null && request.DepartmentId is not null)
        {
            return UnknownDepartment();
        }
        if (!principal.CanAddMembersTo(department))
        {
            return Problems.ExceedsOwnPermissions();
        }
        if (request.Password is null && !links.CanSend)
        {
            return Problems.EmailNotConfigured();
        }

        var user = new User
        {
            Email = User.NormalizeEmail(request.Email),
            Name = request.Name.Trim(),
            Role = role,
            Department = department,
            IsActive = request.IsActive,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        db.Users.Add(user);
        audit.Add(AuditActions.UserCreated, user, $"role: {role.Name}");
        MimeMessage? invite = null;
        if (request.Password is null)
        {
            invite = await links.PrepareInviteAsync(user, ct);
        }
        else
        {
            user.PasswordHash = hasher.HashPassword(user, request.Password);
        }

        if (!await db.TrySaveUniqueAsync(ct))
        {
            return EmailTaken();
        }
        if (invite is not null)
        {
            links.Send(invite);
        }
        return TypedResults.CreatedAtRoute(UserResponse.From(user), "GetUser", new { id = user.Id });
    }

    private static async Task<Results<Accepted, NotFound, ProblemHttpResult>> InviteAsync(
        Guid id, ClaimsPrincipal principal, AppDbContext db, AccountLinks links, AuditLog audit, CancellationToken ct)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id, ct);
        if (user is null)
        {
            return TypedResults.NotFound();
        }
        if (!await db.CanManageAsync(principal, user, ct))
        {
            return Problems.ExceedsOwnPermissions();
        }
        if (user.PasswordHash.Length > 0 || !user.IsActive)
        {
            return Problems.Conflict("Only active users who have not set a password can be invited.");
        }
        if (!links.CanSend)
        {
            return Problems.EmailNotConfigured();
        }

        var invite = await links.PrepareInviteAsync(user, ct);
        audit.Add(AuditActions.UserInvited, user);
        await db.SaveChangesAsync(ct);
        links.Send(invite);
        return TypedResults.Accepted((string?)null);
    }

    private static async Task<Results<Ok<UserResponse>, NotFound, ValidationProblem, ProblemHttpResult>> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        AuditLog audit,
        AccountLinks links,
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
        if (!await db.CanManageAsync(principal, user, ct) || !principal.HoldsAll(role.EffectivePermissions))
        {
            return Problems.ExceedsOwnPermissions();
        }

        var department = await db.Departments.FindAsync([request.DepartmentId], ct);
        if (department is null && request.DepartmentId is not null)
        {
            return UnknownDepartment();
        }
        if (user.DepartmentId != department?.Id && id != principal.GetUserId() && !principal.CanAddMembersTo(department))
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
            ("department", user.Department?.Name ?? "none", department?.Name ?? "none"),
            ("active", user.IsActive ? "yes" : "no", request.IsActive ? "yes" : "no"));
        if (request.Password is not null)
        {
            changes = changes is null ? "password reset" : $"{changes}; password reset";
        }

        if (user.Email != email || request.Password is not null)
        {
            await links.RevokeAsync(id, ct);
        }
        user.Email = email;
        user.Name = name;
        user.Role = role;
        user.Department = department;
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
        if (!await db.CanManageAsync(principal, user, ct))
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

    /// <summary>
    /// Heading a department lets someone decide approvals without the permission, so taking over their account
    /// would grant that too.
    /// </summary>
    internal static async Task<bool> CanManageAsync(
        this AppDbContext db, ClaimsPrincipal principal, User user, CancellationToken ct) =>
        principal.HoldsAll(user.Role.EffectivePermissions)
        && (user.Id == principal.GetUserId()
            || principal.HoldsAll([Permissions.ApprovalsManage])
            || !await db.Departments.AnyAsync(d => d.HeadId == user.Id, ct));

    /// <summary>Heads decide their members' requests, so adding members would widen whose requests they decide.</summary>
    internal static bool CanAddMembersTo(this ClaimsPrincipal principal, Department? department) =>
        department?.HeadId is not { } headId
        || headId != principal.GetUserId()
        || principal.HoldsAll([Permissions.ApprovalsManage]);

    private static ProblemHttpResult EmailTaken() => Problems.Conflict("Email is already in use.");

    private static ValidationProblem UnknownDepartment() =>
        Problems.Invalid("DepartmentId", "Select an existing department.");

    private static ValidationProblem UnknownRole() => Problems.Invalid("RoleId", "Select an existing role.");
}
