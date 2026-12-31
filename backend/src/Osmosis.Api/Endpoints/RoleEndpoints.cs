using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Osmosis.Api.Audit;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;

namespace Osmosis.Api.Endpoints;

public static class RoleEndpoints
{
    public static void MapRoleEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/roles");
        group.MapGet("/", ListAsync).RequireAuthorization(AuthSetup.RolesReadPolicy);
        group.MapPost("/", CreateAsync).RequireAuthorization(Permissions.RolesManage);
        group.MapPut("/{id:guid}", UpdateAsync).RequireAuthorization(Permissions.RolesManage);
        group.MapDelete("/{id:guid}", DeleteAsync).RequireAuthorization(Permissions.RolesManage);
    }

    private static async Task<Ok<List<RoleResponse>>> ListAsync(AppDbContext db, CancellationToken ct)
    {
        var roles = await db.Roles.AsNoTracking()
            .OrderByDescending(r => r.IsSystem).ThenBy(r => r.Name)
            .Select(r => new { Role = r, UserCount = db.Users.Count(u => u.RoleId == r.Id) })
            .ToListAsync(ct);
        return TypedResults.Ok(roles.ConvertAll(r => RoleResponse.From(r.Role, r.UserCount)));
    }

    private static async Task<Results<Ok<RoleResponse>, ValidationProblem, ProblemHttpResult>> CreateAsync(
        RoleRequest request, ClaimsPrincipal principal, AppDbContext db, AuditLog audit, CancellationToken ct)
    {
        if (HasUnknownPermission(request))
        {
            return UnknownPermission();
        }

        var role = new Role { Name = request.Name.Trim(), Permissions = Permissions.Normalize(request.Permissions) };
        if (!principal.HoldsAll(role.Permissions))
        {
            return Problems.ExceedsOwnPermissions();
        }

        db.Roles.Add(role);
        audit.Add(AuditActions.RoleCreated, role, $"permissions: {Join(role.Permissions)}");
        return await db.TrySaveUniqueAsync(ct) ? TypedResults.Ok(RoleResponse.From(role, 0)) : NameTaken();
    }

    private static async Task<Results<Ok<RoleResponse>, NotFound, ValidationProblem, ProblemHttpResult>> UpdateAsync(
        Guid id,
        RoleRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        AuditLog audit,
        CancellationToken ct)
    {
        if (HasUnknownPermission(request))
        {
            return UnknownPermission();
        }

        var role = await db.Roles.FindAsync([id], ct);
        if (role is null)
        {
            return TypedResults.NotFound();
        }
        if (role.IsSystem)
        {
            return SystemRole();
        }

        var name = request.Name.Trim();
        var permissions = Permissions.Normalize(request.Permissions);
        if (!principal.HoldsAll(role.Permissions) || !principal.HoldsAll(permissions))
        {
            return Problems.ExceedsOwnPermissions();
        }

        var changes = AuditLog.Describe(
            ("name", role.Name, name),
            ("permissions", Join(role.Permissions), Join(permissions)));
        role.Name = name;
        role.Permissions = permissions;
        if (changes is not null)
        {
            audit.Add(AuditActions.RoleUpdated, role, changes);
        }

        return await db.TrySaveUniqueAsync(ct)
            ? TypedResults.Ok(RoleResponse.From(role, await db.Users.CountAsync(u => u.RoleId == id, ct)))
            : NameTaken();
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeleteAsync(
        Guid id, ClaimsPrincipal principal, AppDbContext db, AuditLog audit, CancellationToken ct)
    {
        var role = await db.Roles.FindAsync([id], ct);
        if (role is null)
        {
            return TypedResults.NotFound();
        }
        if (role.IsSystem)
        {
            return SystemRole();
        }
        if (!principal.HoldsAll(role.Permissions))
        {
            return Problems.ExceedsOwnPermissions();
        }
        if (await db.Users.AnyAsync(u => u.RoleId == id, ct))
        {
            return Problems.Conflict("This role is still assigned to users.");
        }

        db.Roles.Remove(role);
        audit.Add(AuditActions.RoleDeleted, role);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static string Join(List<string> permissions) =>
        permissions.Count == 0 ? "none" : string.Join(", ", permissions);

    private static bool HasUnknownPermission(RoleRequest request) =>
        request.Permissions.Except(Permissions.All).Any();

    private static ValidationProblem UnknownPermission() =>
        Problems.Invalid("Permissions", "Unknown permission.");

    private static ProblemHttpResult NameTaken() => Problems.Conflict("Role name is already in use.");

    private static ProblemHttpResult SystemRole() => Problems.Conflict("The built-in Admin role cannot be changed.");
}
