using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Osmosis.Api.Audit;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;

namespace Osmosis.Api.Endpoints;

public static class DepartmentEndpoints
{
    public static void MapDepartmentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/departments");
        group.MapGet("/", ListAsync).RequireAuthorization();
        group.MapPost("/", CreateAsync).RequireAuthorization(Permissions.DepartmentsManage);
        group.MapPut("/{id:guid}", UpdateAsync).RequireAuthorization(Permissions.DepartmentsManage);
        group.MapDelete("/{id:guid}", DeleteAsync).RequireAuthorization(Permissions.DepartmentsManage);

        app.MapGet("/api/people", ListPeopleAsync).RequireAuthorization(AuthSetup.PeopleReadPolicy);
    }

    /// <summary>Everyone who can sign in, for choosing a person in a form.</summary>
    private static async Task<Ok<List<PersonResponse>>> ListPeopleAsync(AppDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await db.Users
            .Where(u => u.IsActive)
            .OrderBy(u => u.Name).ThenBy(u => u.Email)
            .Select(u => new PersonResponse(u.Id, u.Name, u.Email))
            .ToListAsync(ct));

    private static async Task<Ok<List<DepartmentResponse>>> ListAsync(AppDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await db.Departments
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentResponse(
                d.Id, d.Name, d.HeadId, d.Head == null ? null : d.Head.Name, db.Users.Count(u => u.DepartmentId == d.Id)))
            .ToListAsync(ct));

    private static async Task<Results<Created, ValidationProblem, ProblemHttpResult>> CreateAsync(
        DepartmentRequest request, ClaimsPrincipal principal, AppDbContext db, AuditLog audit, CancellationToken ct)
    {
        if (request.HeadId is not null && !CanChangeHead(principal))
        {
            return Problems.ExceedsOwnPermissions();
        }
        var (head, unknown) = await FindHeadAsync(request.HeadId, db, ct);
        if (unknown)
        {
            return UnknownHead();
        }

        var department = new Department { Name = request.Name.Trim(), Head = head };
        db.Departments.Add(department);
        audit.Add(AuditActions.DepartmentCreated, department.Id, department.Name, $"head: {NameOf(head)}");
        return await db.TrySaveUniqueAsync(ct) ? TypedResults.Created() : NameTaken();
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem, ProblemHttpResult>> UpdateAsync(
        Guid id, DepartmentRequest request, ClaimsPrincipal principal, AppDbContext db, AuditLog audit, CancellationToken ct)
    {
        var department = await db.Departments.Include(d => d.Head).SingleOrDefaultAsync(d => d.Id == id, ct);
        if (department is null)
        {
            return TypedResults.NotFound();
        }
        var headChanged = request.HeadId != department.HeadId;
        if (headChanged && !CanChangeHead(principal))
        {
            return Problems.ExceedsOwnPermissions();
        }
        var (head, unknown) = headChanged ? await FindHeadAsync(request.HeadId, db, ct) : (department.Head, false);
        if (unknown)
        {
            return UnknownHead();
        }

        var name = request.Name.Trim();
        var changes = AuditLog.Describe(("name", department.Name, name), ("head", NameOf(department.Head), NameOf(head)));
        department.Name = name;
        department.Head = head;
        if (changes is not null)
        {
            audit.Add(AuditActions.DepartmentUpdated, id, name, changes);
        }
        return await db.TrySaveUniqueAsync(ct) ? TypedResults.NoContent() : NameTaken();
    }

    /// <summary>Its members stay, without a department.</summary>
    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        Guid id, AppDbContext db, AuditLog audit, CancellationToken ct)
    {
        var department = await db.Departments.FindAsync([id], ct);
        if (department is null)
        {
            return TypedResults.NotFound();
        }
        db.Departments.Remove(department);
        audit.Add(AuditActions.DepartmentDeleted, id, department.Name);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    /// <summary>Heads decide approvals without holding the permission, so choosing one hands that out.</summary>
    private static bool CanChangeHead(ClaimsPrincipal principal) => principal.HoldsAll([Permissions.ApprovalsManage]);

    private static async Task<(User? Head, bool Unknown)> FindHeadAsync(Guid? id, AppDbContext db, CancellationToken ct)
    {
        if (id is null)
        {
            return (null, false);
        }
        var head = await db.Users.SingleOrDefaultAsync(u => u.Id == id && u.IsActive, ct);
        return (head, head is null);
    }

    private static string NameOf(User? head) => head?.Email ?? "none";

    private static ValidationProblem UnknownHead() => Problems.Invalid("HeadId", "Select an active user.");

    private static ProblemHttpResult NameTaken() => Problems.Conflict("Department name is already in use.");
}
