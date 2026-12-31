using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;

namespace Osmosis.Api.Endpoints;

public static class AuditEndpoints
{
    public static void MapAuditEndpoints(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/audit", ListAsync).RequireAuthorization(Permissions.AuditView);

    /// <param name="from">Inclusive.</param>
    /// <param name="to">Exclusive.</param>
    private static async Task<Ok<PagedResponse<AuditEntry>>> ListAsync(
        AppDbContext db,
        CancellationToken ct,
        string? search = null,
        string? action = null,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        [Range(1, 1_000_000)] int page = 1,
        [Range(1, 100)] int pageSize = 20)
    {
        var query = db.AuditEntries.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(e =>
                e.Target.ToLower().Contains(term) || (e.ActorEmail != null && e.ActorEmail.Contains(term)));
        }
        if (!string.IsNullOrEmpty(action))
        {
            query = query.Where(e => e.Action == action);
        }
        if (from is not null)
        {
            var start = from.Value.UtcDateTime;
            query = query.Where(e => e.At >= start);
        }
        if (to is not null)
        {
            var end = to.Value.UtcDateTime;
            query = query.Where(e => e.At < end);
        }

        var total = await query.CountAsync(ct);
        var entries = await query
            .OrderByDescending(e => e.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return TypedResults.Ok(new PagedResponse<AuditEntry>(entries, total, page, pageSize));
    }
}
