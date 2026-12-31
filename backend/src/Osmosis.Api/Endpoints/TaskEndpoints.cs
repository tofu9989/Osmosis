using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Osmosis.Api.Audit;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;

namespace Osmosis.Api.Endpoints;

/// <summary>
/// Everyone sees the tasks assigned to or created by them and can add tasks for themselves.
/// <see cref="Permissions.TasksManage"/> opens every task and lets its holder assign them to others.
/// </summary>
public static class TaskEndpoints
{
    public static void MapTaskEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/tasks").RequireAuthorization();
        group.MapGet("/", ListAsync);
        group.MapPost("/", CreateAsync);
        group.MapPut("/{id:guid}", UpdateAsync);
        group.MapPut("/{id:guid}/status", UpdateStatusAsync);
        group.MapDelete("/{id:guid}", DeleteAsync);
    }

    private static async Task<Ok<PagedResponse<TaskResponse>>> ListAsync(
        ClaimsPrincipal principal,
        AppDbContext db,
        CompanyClock clock,
        CancellationToken ct,
        string? search = null,
        EnumQuery<TaskItemStatus>? status = null,
        bool mine = false,
        [Range(1, 1_000_000)] int page = 1,
        [Range(1, 100)] int pageSize = 20)
    {
        var me = principal.GetUserId();
        var manages = principal.HoldsAll([Permissions.TasksManage]);
        var query = db.Tasks.VisibleTo(principal);
        if (mine)
        {
            query = query.Where(t => t.AssigneeId == me);
        }
        if (status?.Value is { } wanted)
        {
            query = query.Where(t => t.Status == wanted);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(t => t.Title.ToLower().Contains(term));
        }

        var today = clock.Today;
        var total = await query.CountAsync(ct);
        var tasks = await query
            .OrderBy(t => t.Status == TaskItemStatus.Done)
            .ThenBy(t => t.DueDate == null)
            .ThenBy(t => t.DueDate)
            .ThenByDescending(t => t.CreatedAt)
            .ThenBy(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TaskResponse(
                t.Id,
                t.Title,
                t.Description,
                t.Status,
                t.DueDate,
                t.Status != TaskItemStatus.Done && t.DueDate < today,
                t.AssigneeId,
                t.Assignee == null ? null : t.Assignee.Name,
                t.Creator == null ? null : t.Creator.Name,
                manages || t.CreatorId == me))
            .ToListAsync(ct);
        return TypedResults.Ok(new PagedResponse<TaskResponse>(tasks, total, page, pageSize));
    }

    private static async Task<Results<Created, ValidationProblem, ProblemHttpResult>> CreateAsync(
        TaskRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        AuditLog audit,
        CompanyClock clock,
        CancellationToken ct)
    {
        if (!CanAssignTo(principal, request.AssigneeId))
        {
            return Problems.ExceedsOwnPermissions();
        }
        if (!await IsActiveAsync(request.AssigneeId, db, ct))
        {
            return UnknownAssignee();
        }

        var task = new TaskItem
        {
            Title = request.Title.Trim(),
            Description = Clean(request.Description),
            DueDate = request.DueDate,
            AssigneeId = request.AssigneeId,
            CreatorId = principal.GetUserId(),
            CreatedAt = clock.UtcNow,
        };
        db.Tasks.Add(task);
        audit.Add(AuditActions.TaskCreated, task.Id, task.Title);
        await db.SaveChangesAsync(ct);
        return TypedResults.Created();
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem, ProblemHttpResult>> UpdateAsync(
        Guid id, TaskRequest request, ClaimsPrincipal principal, AppDbContext db, AuditLog audit, CancellationToken ct)
    {
        var task = await db.Tasks.VisibleTo(principal).SingleOrDefaultAsync(t => t.Id == id, ct);
        if (task is null)
        {
            return TypedResults.NotFound();
        }
        var assigneeChanged = task.AssigneeId != request.AssigneeId;
        if (!CanEdit(principal, task) || (assigneeChanged && !CanAssignTo(principal, request.AssigneeId)))
        {
            return Problems.ExceedsOwnPermissions();
        }
        if (assigneeChanged && !await IsActiveAsync(request.AssigneeId, db, ct))
        {
            return UnknownAssignee();
        }

        task.Title = request.Title.Trim();
        task.Description = Clean(request.Description);
        task.DueDate = request.DueDate;
        task.AssigneeId = request.AssigneeId;
        if (db.ChangeTracker.HasChanges())
        {
            audit.Add(AuditActions.TaskUpdated, id, task.Title);
            await db.SaveChangesAsync(ct);
        }
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> UpdateStatusAsync(
        Guid id, TaskStatusRequest request, ClaimsPrincipal principal, AppDbContext db, CancellationToken ct)
    {
        var updated = await db.Tasks.VisibleTo(principal).Where(t => t.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.Status, request.Status), ct);
        return updated == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeleteAsync(
        Guid id, ClaimsPrincipal principal, AppDbContext db, AuditLog audit, CancellationToken ct)
    {
        var task = await db.Tasks.VisibleTo(principal).SingleOrDefaultAsync(t => t.Id == id, ct);
        if (task is null)
        {
            return TypedResults.NotFound();
        }
        if (!CanEdit(principal, task))
        {
            return Problems.ExceedsOwnPermissions();
        }
        db.Tasks.Remove(task);
        audit.Add(AuditActions.TaskDeleted, id, task.Title);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static IQueryable<TaskItem> VisibleTo(this IQueryable<TaskItem> tasks, ClaimsPrincipal principal)
    {
        var me = principal.GetUserId();
        return principal.HoldsAll([Permissions.TasksManage])
            ? tasks
            : tasks.Where(t => t.AssigneeId == me || t.CreatorId == me);
    }

    private static bool CanEdit(ClaimsPrincipal principal, TaskItem task) =>
        principal.HoldsAll([Permissions.TasksManage]) || task.CreatorId == principal.GetUserId();

    private static bool CanAssignTo(ClaimsPrincipal principal, Guid assigneeId) =>
        assigneeId == principal.GetUserId() || principal.HoldsAll([Permissions.TasksManage]);

    private static Task<bool> IsActiveAsync(Guid userId, AppDbContext db, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.Id == userId && u.IsActive, ct);

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static ValidationProblem UnknownAssignee() => Problems.Invalid("AssigneeId", "Select an active user.");
}
