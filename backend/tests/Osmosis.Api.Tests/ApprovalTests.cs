using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;
using Osmosis.Api.Endpoints;

namespace Osmosis.Api.Tests;

public sealed class ApprovalTests : IAsyncLifetime
{
    private static readonly object Expense = new { type = "expense", reason = "Taxi", amount = 250.50m };

    private readonly ApiFactory api = new();
    private HttpClient admin = null!;
    private HttpClient head = null!;
    private HttpClient jane = null!;
    private HttpClient outsider = null!;

    public async Task InitializeAsync()
    {
        admin = await api.AdminClientAsync();
        (head, var headUser) = await api.SignInWithAsync(admin, "head@test.local");
        (jane, var janeUser) = await api.SignInWithAsync(admin, "jane@test.local");
        (outsider, _) = await api.SignInWithAsync(admin, "outsider@test.local");

        (await admin.PostAsJsonAsync("/api/departments", new DepartmentRequest("Sales", headUser.Id))).EnsureSuccessStatusCode();
        var sales = (await admin.GetFromJsonAsync<List<DepartmentResponse>>("/api/departments", ApiFactory.Json))!.Single();
        foreach (var user in new[] { headUser, janeUser })
        {
            (await admin.PutAsJsonAsync($"/api/users/{user.Id}",
                new UpdateUserRequest(user.Email, user.Name, user.Role.Id, true, null, sales.Id))).EnsureSuccessStatusCode();
        }
    }

    public async Task DisposeAsync() => await api.DisposeAsync();

    [Fact]
    public async Task The_department_head_decides_and_the_requester_sees_the_outcome()
    {
        await RequestAsync(jane, new { type = "leave", reason = "Holiday", startDate = "2030-01-01", endDate = "2030-01-03" });
        Assert.Equal(new ApprovalSummaryResponse(true, 1), await SummaryAsync(head));
        var id = Assert.Single(await ListAsync(head, "?box=team")).Id;

        Assert.Equal(HttpStatusCode.BadRequest, (await DecideAsync(head, id, approve: false)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await DecideAsync(head, id, approve: false, "Busy week")).StatusCode);

        var outcome = Assert.Single(await ListAsync(jane));
        Assert.Equal((ApprovalStatus.Rejected, "head@test.local", "Busy week"),
            (outcome.Status, outcome.DeciderName, outcome.DecisionNote));
        Assert.Equal(0, (await SummaryAsync(head)).Pending);
        Assert.Equal(HttpStatusCode.Conflict, (await DecideAsync(head, id, approve: true)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await jane.PostAsync($"/api/approvals/{id}/cancel", null)).StatusCode);
    }

    [Fact]
    public async Task Nobody_decides_their_own_request()
    {
        await RequestAsync(head, Expense);
        await RequestAsync(admin, Expense);
        var headRequest = Assert.Single(await ListAsync(head)).Id;
        var adminRequest = Assert.Single(await ListAsync(admin)).Id;

        Assert.Equal(HttpStatusCode.NotFound, (await DecideAsync(head, headRequest, approve: true)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await DecideAsync(admin, adminRequest, approve: true)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await DecideAsync(admin, headRequest, approve: true)).StatusCode);
    }

    [Fact]
    public async Task People_outside_the_department_cannot_see_decide_or_cancel()
    {
        await RequestAsync(jane, Expense);
        var id = Assert.Single(await ListAsync(jane)).Id;

        Assert.Equal(new ApprovalSummaryResponse(false, 0), await SummaryAsync(outsider));
        Assert.Empty(await ListAsync(outsider, "?box=team"));
        Assert.Equal(HttpStatusCode.NotFound, (await DecideAsync(outsider, id, approve: true)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await head.PostAsync($"/api/approvals/{id}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await jane.PostAsync($"/api/approvals/{id}/cancel", null)).StatusCode);
    }

    [Fact]
    public async Task A_request_outlives_the_account_that_made_it()
    {
        await RequestAsync(jane, Expense);
        var users = await admin.GetFromJsonAsync<PagedResponse<UserResponse>>("/api/users?search=jane", ApiFactory.Json);

        (await admin.DeleteAsync($"/api/users/{users!.Items.Single().Id}")).EnsureSuccessStatusCode();

        var kept = Assert.Single(await ListAsync(admin, "?box=team"));
        Assert.Equal(("jane@test.local", 250.50m), (kept.RequesterName, kept.Amount));
    }

    [Fact]
    public async Task Only_one_of_two_simultaneous_decisions_is_saved()
    {
        await RequestAsync(jane, Expense);
        using var first = api.Services.CreateScope();
        using var second = api.Services.CreateScope();
        var firstDb = first.ServiceProvider.GetRequiredService<AppDbContext>();
        var secondDb = second.ServiceProvider.GetRequiredService<AppDbContext>();
        (await firstDb.Approvals.SingleAsync()).Status = ApprovalStatus.Approved;
        (await secondDb.Approvals.SingleAsync()).Status = ApprovalStatus.Cancelled;

        await firstDb.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondDb.SaveChangesAsync());
    }

    public static TheoryData<object> InvalidRequests => new()
    {
        new { type = "leave", reason = "Holiday", startDate = "2030-01-03", endDate = "2030-01-01" },
        new { type = "leave", reason = "Holiday", startDate = "2030-01-03" },
        new { type = "expense", reason = "Taxi" },
        new { type = "expense", reason = "Taxi", amount = 0 },
        new { type = "expense", reason = "Taxi", amount = 1.005m },
        new { type = "expense", reason = "", amount = 10 },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task Rejects_incomplete_requests(object request) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await jane.PostAsJsonAsync("/api/approvals", request)).StatusCode);

    private static async Task RequestAsync(HttpClient client, object request) =>
        (await client.PostAsJsonAsync("/api/approvals", request)).EnsureSuccessStatusCode();

    private static Task<HttpResponseMessage> DecideAsync(HttpClient client, Guid id, bool approve, string? note = null) =>
        client.PostAsJsonAsync($"/api/approvals/{id}/decision", new DecisionRequest(approve, note));

    private static async Task<ApprovalSummaryResponse> SummaryAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<ApprovalSummaryResponse>("/api/approvals/summary", ApiFactory.Json))!;

    private static async Task<IReadOnlyList<ApprovalResponse>> ListAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<PagedResponse<ApprovalResponse>>($"/api/approvals{query}", ApiFactory.Json))!.Items;
}
