using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Osmosis.Api.Audit;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;

namespace Osmosis.Api.Endpoints;

public static class DashboardEndpoints
{
    private const int Days = 30;

    public static void MapDashboardEndpoints(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/dashboard", GetAsync).RequireAuthorization(Permissions.DashboardView);

    private static async Task<Ok<DashboardResponse>> GetAsync(
        AppDbContext db, CompanyClock clock, CancellationToken ct)
    {
        var firstDay = clock.Today.AddDays(1 - Days);
        var since = clock.StartOfDayUtc(firstDay);
        var users = db.Users.AsNoTracking();
        var recent = await users
            .OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id)
            .Take(5)
            .Select(u => new RecentUserResponse(u.Id, u.Name, u.Email, u.CreatedAt))
            .ToListAsync(ct);
        var created = await CountByDayAsync(
            users.Where(u => u.CreatedAt >= since).Select(u => u.CreatedAt), clock, ct);
        var signIns = await CountByDayAsync(
            db.AuditEntries.Where(e => e.At >= since && e.Action == AuditActions.Login).Select(e => e.At), clock, ct);

        return TypedResults.Ok(new DashboardResponse(
            await users.CountAsync(ct),
            await users.CountAsync(u => u.IsActive, ct),
            await users.CountAsync(u => u.RoleId == Role.AdminId, ct),
            created.Values.Sum(),
            recent,
            [
                .. Enumerable.Range(0, Days).Select(firstDay.AddDays).Select(day =>
                    new DailyActivity(day, created.GetValueOrDefault(day), signIns.GetValueOrDefault(day))),
            ]));
    }

    // Grouped here because the two databases convert time zones differently; streaming keeps memory flat.
    private static async Task<Dictionary<DateOnly, int>> CountByDayAsync(
        IQueryable<DateTime> times, CompanyClock clock, CancellationToken ct)
    {
        var counts = new Dictionary<DateOnly, int>();
        await foreach (var time in times.AsAsyncEnumerable().WithCancellation(ct))
        {
            var day = clock.ToLocalDate(time);
            counts[day] = counts.GetValueOrDefault(day) + 1;
        }
        return counts;
    }
}
