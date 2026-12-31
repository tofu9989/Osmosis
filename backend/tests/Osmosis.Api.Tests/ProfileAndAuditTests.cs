using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Osmosis.Api.Audit;
using Osmosis.Api.Data;
using Osmosis.Api.Endpoints;

namespace Osmosis.Api.Tests;

public sealed class ProfileAndAuditTests : IAsyncLifetime
{
    private readonly ApiFactory api = new();
    private HttpClient admin = null!;

    public async Task InitializeAsync() => admin = await api.AdminClientAsync();

    public async Task DisposeAsync() => await api.DisposeAsync();

    [Fact]
    public async Task UpdateProfile_ChangesOnlyTheCallersName()
    {
        var user = await ApiFactory.CreateUserAsync(admin, "user@test.local", "Before");
        var session = await api.ClientForAsync(user.Email);

        await session.PutAsJsonAsync("/api/auth/me", new { name = " After ", roleId = Role.AdminId });

        var me = await session.GetFromJsonAsync<UserResponse>("/api/auth/me");
        Assert.Equal(("After", "User"), (me!.Name, me.Role.Name));
        var entry = Assert.Single((await AuditAsync($"?action={AuditActions.ProfileUpdated}")).Items);
        Assert.Equal("name: Before → After", entry.Details);
    }

    [Fact]
    public async Task ChangePassword_KeepsThisSessionAndEndsOthers()
    {
        await ApiFactory.CreateUserAsync(admin, "user@test.local");
        var current = await api.ClientForAsync("user@test.local");
        var other = await api.ClientForAsync("user@test.local");

        var response = await current.PostAsJsonAsync(
            "/api/auth/change-password", new ChangePasswordRequest(ApiFactory.Password, "N3wPassword!"));
        var renewed = await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<LoginResponse>();
        current.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", renewed!.AccessToken);

        Assert.Equal(HttpStatusCode.OK, (await current.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.LoginAsync("user@test.local", "N3wPassword!")).StatusCode);
    }

    [Theory]
    [InlineData("wrong-password", "N3wPassword!")]
    [InlineData(ApiFactory.Password, "short")]
    public async Task ChangePassword_RejectsInvalidInput(string current, string next)
    {
        var response = await admin.PostAsJsonAsync(
            "/api/auth/change-password", new ChangePasswordRequest(current, next));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Audit_RecordsWhoDidWhat_WithoutPasswords()
    {
        var user = await ApiFactory.CreateUserAsync(admin, "user@test.local", "Jane");
        await admin.PutAsJsonAsync(
            $"/api/users/{user.Id}", new UpdateUserRequest(user.Email, "Janet", Role.UserId, false, "S3cretValue!"));
        await admin.DeleteAsync($"/api/users/{user.Id}");

        var entries = (await AuditAsync("?search=USER@test")).Items;

        Assert.Equal(
            [AuditActions.UserDeleted, AuditActions.UserUpdated, AuditActions.UserCreated],
            entries.Select(e => e.Action));
        Assert.All(entries, e => Assert.Equal(ApiFactory.AdminEmail, e.ActorEmail));
        Assert.Equal("name: Jane → Janet; active: yes → no; password reset", entries[1].Details);
    }

    [Fact]
    public async Task Audit_RecordsLogins_AndRejectedChangesLeaveNoEntry()
    {
        await api.LoginAsync("ghost@test.local");
        await admin.PostAsJsonAsync(
            "/api/users", new CreateUserRequest(ApiFactory.AdminEmail, "Dup", Role.UserId, ApiFactory.Password));

        var failed = Assert.Single((await AuditAsync($"?action={AuditActions.LoginFailed}")).Items);
        var login = Assert.Single((await AuditAsync($"?action={AuditActions.Login}")).Items);

        Assert.Equal(("ghost@test.local", null), (failed.Target, failed.ActorEmail));
        Assert.Equal(ApiFactory.AdminEmail, login.ActorEmail);
        Assert.Equal(0, (await AuditAsync($"?action={AuditActions.UserCreated}")).Total);
    }

    [Fact]
    public async Task Audit_FiltersByTimeRange()
    {
        var now = DateTimeOffset.UtcNow;
        string At(int minutes) => Uri.EscapeDataString(now.AddMinutes(minutes).ToOffset(TimeSpan.FromHours(7)).ToString("O"));

        Assert.Equal(1, (await AuditAsync($"?from={At(-5)}&to={At(5)}")).Total);
        Assert.Equal(0, (await AuditAsync($"?from={At(5)}")).Total);
        Assert.Equal(0, (await AuditAsync($"?to={At(-5)}")).Total);
    }

    private async Task<PagedResponse<AuditEntry>> AuditAsync(string query) =>
        (await admin.GetFromJsonAsync<PagedResponse<AuditEntry>>("/api/audit" + query))!;
}
