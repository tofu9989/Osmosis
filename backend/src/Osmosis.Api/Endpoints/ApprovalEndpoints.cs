using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Osmosis.Api.Audit;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;

namespace Osmosis.Api.Endpoints;

/// <summary>
/// Anyone can ask. The head of the requester's current department decides, or anyone holding
/// <see cref="Permissions.ApprovalsManage"/>, but never the requester.
/// </summary>
public static class ApprovalEndpoints
{
    private const decimal MaxAmount = 100_000_000;

    private enum Box { Mine, Team }

    public static void MapApprovalEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/approvals").RequireAuthorization();
        group.MapGet("/", ListAsync);
        group.MapGet("/summary", SummaryAsync);
        group.MapPost("/", CreateAsync);
        group.MapPost("/{id:guid}/decision", DecideAsync);
        group.MapPost("/{id:guid}/cancel", CancelAsync);
    }

    private static async Task<Ok<PagedResponse<ApprovalResponse>>> ListAsync(
        ClaimsPrincipal principal,
        AppDbContext db,
        CancellationToken ct,
        EnumQuery<Box>? box = null,
        EnumQuery<ApprovalStatus>? status = null,
        [Range(1, 1_000_000)] int page = 1,
        [Range(1, 100)] int pageSize = 20)
    {
        var query = box?.Value == Box.Team ? db.Approvals.ReviewableBy(principal) : db.Approvals.RequestedBy(principal);
        if (status?.Value is { } wanted)
        {
            query = query.Where(a => a.Status == wanted);
        }

        var total = await query.CountAsync(ct);
        var approvals = await query
            .OrderByDescending(a => a.Status == ApprovalStatus.Pending)
            .ThenByDescending(a => a.CreatedAt)
            .ThenBy(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new ApprovalResponse(
                a.Id,
                a.Type,
                a.Status,
                a.RequesterName,
                a.StartDate,
                a.EndDate,
                a.Amount,
                a.Reason,
                a.CreatedAt,
                a.DeciderName,
                a.DecidedAt,
                a.DecisionNote))
            .ToListAsync(ct);
        return TypedResults.Ok(new PagedResponse<ApprovalResponse>(approvals, total, page, pageSize));
    }

    private static async Task<Ok<ApprovalSummaryResponse>> SummaryAsync(
        ClaimsPrincipal principal, AppDbContext db, CancellationToken ct)
    {
        var me = principal.GetUserId();
        var canReview = principal.HoldsAll([Permissions.ApprovalsManage])
            || await db.Departments.AnyAsync(d => d.HeadId == me, ct);
        var pending = canReview
            ? await db.Approvals.ReviewableBy(principal).CountAsync(a => a.Status == ApprovalStatus.Pending, ct)
            : 0;
        return TypedResults.Ok(new ApprovalSummaryResponse(canReview, pending));
    }

    private static async Task<Results<Created, ValidationProblem>> CreateAsync(
        ApprovalCreateRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        AuditLog audit,
        CompanyClock clock,
        CancellationToken ct)
    {
        var isLeave = request.Type == ApprovalType.Leave;
        if (isLeave && (request.StartDate is null || request.EndDate is null || request.EndDate < request.StartDate))
        {
            return Problems.Invalid("EndDate", "Choose a first day and a last day that is not before it.");
        }
        if (!isLeave && (request.Amount is not (> 0 and <= MaxAmount) || request.Amount != decimal.Round(request.Amount.Value, 2)))
        {
            return Problems.Invalid("Amount", "Enter an amount above zero with at most two decimals.");
        }

        var requester = await db.CurrentUserAsync(principal, ct);
        var approval = new ApprovalRequest
        {
            Type = request.Type,
            RequesterId = requester.Id,
            RequesterName = requester.Name,
            StartDate = isLeave ? request.StartDate : null,
            EndDate = isLeave ? request.EndDate : null,
            Amount = isLeave ? null : request.Amount,
            Reason = request.Reason.Trim(),
            CreatedAt = clock.UtcNow,
        };
        db.Approvals.Add(approval);
        Record(audit, AuditActions.ApprovalRequested, approval);
        await db.SaveChangesAsync(ct);
        return TypedResults.Created();
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem, ProblemHttpResult>> DecideAsync(
        Guid id,
        DecisionRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        AuditLog audit,
        CompanyClock clock,
        CancellationToken ct)
    {
        var approval = await db.Approvals.ReviewableBy(principal).SingleOrDefaultAsync(a => a.Id == id, ct);
        if (approval is null)
        {
            return TypedResults.NotFound();
        }
        if (!request.Approve && string.IsNullOrWhiteSpace(request.Note))
        {
            return Problems.Invalid("Note", "Say why the request is rejected.");
        }

        approval.DeciderName = (await db.CurrentUserAsync(principal, ct)).Name;
        approval.DecidedAt = clock.UtcNow;
        approval.DecisionNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        return request.Approve
            ? await CloseAsync(approval, ApprovalStatus.Approved, AuditActions.ApprovalApproved, db, audit, ct)
            : await CloseAsync(approval, ApprovalStatus.Rejected, AuditActions.ApprovalRejected, db, audit, ct);
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem, ProblemHttpResult>> CancelAsync(
        Guid id, ClaimsPrincipal principal, AppDbContext db, AuditLog audit, CancellationToken ct)
    {
        var approval = await db.Approvals.RequestedBy(principal).SingleOrDefaultAsync(a => a.Id == id, ct);
        return approval is null
            ? TypedResults.NotFound()
            : await CloseAsync(approval, ApprovalStatus.Cancelled, AuditActions.ApprovalCancelled, db, audit, ct);
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem, ProblemHttpResult>> CloseAsync(
        ApprovalRequest approval, ApprovalStatus status, string action, AppDbContext db, AuditLog audit, CancellationToken ct)
    {
        if (approval.Status != ApprovalStatus.Pending)
        {
            return AlreadyClosed();
        }
        approval.Status = status;
        Record(audit, action, approval);
        try
        {
            await db.SaveChangesAsync(ct);
            return TypedResults.NoContent();
        }
        catch (DbUpdateConcurrencyException)
        {
            return AlreadyClosed();
        }
    }

    private static IQueryable<ApprovalRequest> RequestedBy(this IQueryable<ApprovalRequest> approvals, ClaimsPrincipal principal)
    {
        var me = principal.GetUserId();
        return approvals.Where(a => a.RequesterId == me);
    }

    private static IQueryable<ApprovalRequest> ReviewableBy(this IQueryable<ApprovalRequest> approvals, ClaimsPrincipal principal)
    {
        var me = principal.GetUserId();
        var others = approvals.Where(a => a.RequesterId != me);
        return principal.HoldsAll([Permissions.ApprovalsManage])
            ? others
            : others.Where(a => a.Requester!.Department!.HeadId == me);
    }

    private static void Record(AuditLog audit, string action, ApprovalRequest approval) =>
        audit.Add(action, approval.Id, approval.RequesterName, approval.Type == ApprovalType.Leave
            ? string.Create(CultureInfo.InvariantCulture, $"Leave: {approval.StartDate:yyyy-MM-dd} – {approval.EndDate:yyyy-MM-dd}")
            : string.Create(CultureInfo.InvariantCulture, $"Expense: {approval.Amount:N2} THB"));

    private static ProblemHttpResult AlreadyClosed() =>
        Problems.Conflict("This request has already been decided or cancelled.");
}
