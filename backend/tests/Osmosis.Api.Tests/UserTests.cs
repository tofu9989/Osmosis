using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Osmosis.Api.Data;
using Osmosis.Api.Endpoints;

namespace Osmosis.Api.Tests;

public sealed class UserTests : IAsyncLifetime
{
    private readonly ApiFactory api = new();
    private HttpClient admin = null!;

    public async Task InitializeAsync() => admin = await api.AdminClientAsync();

    public async Task DisposeAsync() => await api.DisposeAsync();

    [Theory]
    [InlineData("/api/users")]
    [InlineData("/api/dashboard")]
    [InlineData("/api/roles")]
    [InlineData("/api/audit")]
    public async Task ProtectedEndpoints_AreForbiddenWithoutPermission(string url)
    {
        await ApiFactory.CreateUserAsync(admin, "user@test.local");
        var client = await api.ClientForAsync("user@test.local");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Create_NormalizesInput_AndRejectsDuplicateEmail()
    {
        var created = await ApiFactory.CreateUserAsync(admin, "Jane@Test.Local", " Jane ");
        var duplicate = await admin.PostAsJsonAsync(
            "/api/users", new CreateUserRequest("jane@test.local", "Other", Role.UserId, ApiFactory.Password),
            ApiFactory.Json);

        Assert.Equal(("jane@test.local", "Jane"), (created.Email, created.Name));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Theory]
    [InlineData("""{"email":"bad","name":"A","password":"Passw0rd!","roleId":"00000000-0000-0000-0000-000000000002"}""")]
    [InlineData("""{"email":"a@test.local","name":" ","password":"Passw0rd!","roleId":"00000000-0000-0000-0000-000000000002"}""")]
    [InlineData("""{"email":"a@test.local","name":"A","password":"short","roleId":"00000000-0000-0000-0000-000000000002"}""")]
    [InlineData("""{"email":"a@test.local","name":"A","password":"Passw0rd!","roleId":"00000000-0000-0000-0000-0000000000ff"}""")]
    [InlineData("""{"email":"a@test.local","name":"A","password":"Passw0rd!"}""")]
    public async Task Create_RejectsInvalidInput(string json)
    {
        var response = await admin.PostAsync(
            "/api/users", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_FiltersAndPages()
    {
        await ApiFactory.CreateUserAsync(admin, "alpha@test.local", "Team One");
        await ApiFactory.CreateUserAsync(admin, "beta@test.local", "Team Two");
        await ApiFactory.CreateUserAsync(admin, "gamma@test.local", "Solo", Role.AdminId);

        var secondPage = await ListAsync("?search=TEAM&page=2&pageSize=1");
        var admins = await ListAsync($"?roleId={Role.AdminId}&search=gamma");
        var inactive = await ListAsync("?isActive=false");

        Assert.Equal(2, secondPage.Total);
        Assert.Equal("alpha@test.local", Assert.Single(secondPage.Items).Email);
        Assert.Equal("gamma@test.local", Assert.Single(admins.Items).Email);
        Assert.Empty(inactive.Items);
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=101")]
    public async Task List_RejectsOutOfRangePaging(string query) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/users" + query)).StatusCode);

    [Fact]
    public async Task Update_ProfileOnly_KeepsSessionAndPassword()
    {
        var user = await ApiFactory.CreateUserAsync(admin, "user@test.local");
        var session = await api.ClientForAsync(user.Email);

        var response = await UpdateAsync(user.Id, new("user@test.local", "Renamed", Role.UserId, true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await session.GetFromJsonAsync<UserResponse>("/api/auth/me", ApiFactory.Json);
        Assert.Equal("Renamed", me!.Name);
        Assert.Equal(HttpStatusCode.OK, (await api.LoginAsync(user.Email)).StatusCode);
    }

    [Fact]
    public async Task Update_NewPassword_RevokesSessionAndReplacesPassword()
    {
        var user = await ApiFactory.CreateUserAsync(admin, "user@test.local");
        var session = await api.ClientForAsync(user.Email);

        await UpdateAsync(user.Id, new(user.Email, user.Name, Role.UserId, true, "N3wPassword!"));

        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.LoginAsync(user.Email)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.LoginAsync(user.Email, "N3wPassword!")).StatusCode);
    }

    [Fact]
    public async Task Update_Deactivating_RevokesSessionAndBlocksLogin()
    {
        var user = await ApiFactory.CreateUserAsync(admin, "user@test.local");
        var session = await api.ClientForAsync(user.Email);

        await UpdateAsync(user.Id, new(user.Email, user.Name, Role.UserId, false));

        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.LoginAsync(user.Email)).StatusCode);
    }

    [Fact]
    public async Task Update_RejectsEmailOfAnotherUser()
    {
        var user = await ApiFactory.CreateUserAsync(admin, "user@test.local");

        var response = await UpdateAsync(user.Id, new(ApiFactory.AdminEmail, user.Name, Role.UserId, true));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Admin_CannotLockThemselvesOut()
    {
        var me = (await admin.GetFromJsonAsync<UserResponse>("/api/auth/me", ApiFactory.Json))!;

        var demote = await UpdateAsync(me.Id, new(me.Email, me.Name, Role.UserId, true));
        var deactivate = await UpdateAsync(me.Id, new(me.Email, me.Name, Role.AdminId, false));
        var delete = await admin.DeleteAsync($"/api/users/{me.Id}");

        Assert.All([demote, deactivate, delete], r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
    }

    [Fact]
    public async Task Delete_RemovesUser_AndRevokesSession()
    {
        var user = await ApiFactory.CreateUserAsync(admin, "user@test.local");
        var session = await api.ClientForAsync(user.Email);

        var first = await admin.DeleteAsync($"/api/users/{user.Id}");
        var second = await admin.DeleteAsync($"/api/users/{user.Id}");

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Dashboard_ReportsCounts()
    {
        var user = await ApiFactory.CreateUserAsync(admin, "user@test.local");
        await UpdateAsync(user.Id, new(user.Email, user.Name, Role.UserId, false));

        var stats = await admin.GetFromJsonAsync<DashboardResponse>("/api/dashboard", ApiFactory.Json);

        Assert.Equal((2, 1, 1, 2), (stats!.TotalUsers, stats.ActiveUsers, stats.AdminUsers, stats.NewUsersLast30Days));
        Assert.Equal(user.Id, stats.RecentUsers[0].Id);
        Assert.Equal(30, stats.Daily.Count);
        Assert.Equal((2, 1), (stats.Daily[^1].NewUsers, stats.Daily[^1].SignIns));
    }

    [Fact]
    public async Task Dashboard_DoesNotRevealAccountSecurityDetails()
    {
        var stats = await admin.GetFromJsonAsync<JsonElement>("/api/dashboard");

        var recent = Assert.Single(stats.GetProperty("recentUsers").EnumerateArray());
        Assert.Equal(["createdAt", "email", "id", "name"], recent.EnumerateObject().Select(p => p.Name).Order());
    }

    private Task<HttpResponseMessage> UpdateAsync(Guid id, UpdateUserRequest request) =>
        admin.PutAsJsonAsync($"/api/users/{id}", request, ApiFactory.Json);

    private async Task<PagedResponse<UserResponse>> ListAsync(string query) =>
        (await admin.GetFromJsonAsync<PagedResponse<UserResponse>>("/api/users" + query, ApiFactory.Json))!;
}
