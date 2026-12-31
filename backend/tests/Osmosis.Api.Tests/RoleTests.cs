using System.Net;
using System.Net.Http.Json;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;
using Osmosis.Api.Endpoints;

namespace Osmosis.Api.Tests;

public sealed class RoleTests : IAsyncLifetime
{
    private readonly ApiFactory api = new();
    private HttpClient admin = null!;

    public async Task InitializeAsync() => admin = await api.AdminClientAsync();

    public async Task DisposeAsync() => await api.DisposeAsync();

    [Fact]
    public async Task ManagingUsers_ImpliesViewingThem()
    {
        var role = await CreateRoleAsync("Support", Permissions.UsersManage);

        Assert.Equal([Permissions.UsersView, Permissions.UsersManage], role.Permissions);
    }

    [Fact]
    public async Task ChangingPermissions_AppliesToExistingSessions()
    {
        var role = await CreateRoleAsync("Viewer", Permissions.UsersView);
        var session = await SignInWithRoleAsync(role);

        Assert.Equal(HttpStatusCode.OK, (await session.GetAsync("/api/users")).StatusCode);
        await admin.PutAsJsonAsync($"/api/roles/{role.Id}", new RoleRequest("Viewer", [Permissions.AuditView]));

        Assert.Equal(HttpStatusCode.Forbidden, (await session.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await session.GetAsync("/api/audit")).StatusCode);
    }

    [Fact]
    public async Task UserManager_CannotEscalateToAdmin()
    {
        var session = await SignInWithRoleAsync(await CreateRoleAsync("Support", Permissions.UsersManage));
        var me = (await session.GetFromJsonAsync<UserResponse>("/api/auth/me"))!;
        var boss = (await admin.GetFromJsonAsync<UserResponse>("/api/auth/me"))!;
        var plain = await ApiFactory.CreateUserAsync(admin, "plain@test.local");

        HttpResponseMessage[] denied =
        [
            await session.PostAsJsonAsync(
                "/api/users", new CreateUserRequest("x@test.local", "X", Role.AdminId, ApiFactory.Password)),
            await PutUserAsync(session, me, Role.AdminId),
            await PutUserAsync(session, plain, Role.AdminId),
            await PutUserAsync(session, boss, Role.AdminId, "Hijacked1!"),
            await PutUserAsync(session, boss, Role.UserId),
            await session.DeleteAsync($"/api/users/{boss.Id}"),
        ];

        Assert.All(denied, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
        Assert.Equal(HttpStatusCode.OK, (await PutUserAsync(session, plain, Role.UserId, "Allowed1!")).StatusCode);
    }

    [Fact]
    public async Task RoleManager_CannotGrantOrEditBeyondOwnPermissions()
    {
        var stronger = await CreateRoleAsync("Auditor", Permissions.AuditView);
        var own = await CreateRoleAsync("Role manager", Permissions.RolesManage);
        var session = await SignInWithRoleAsync(own);

        HttpResponseMessage[] denied =
        [
            await session.PostAsJsonAsync("/api/roles", new RoleRequest("New", [Permissions.AuditView])),
            await session.PutAsJsonAsync($"/api/roles/{own.Id}", new RoleRequest(own.Name, [.. Permissions.All])),
            await session.PutAsJsonAsync($"/api/roles/{stronger.Id}", new RoleRequest("Weakened", [])),
            await session.DeleteAsync($"/api/roles/{stronger.Id}"),
        ];

        Assert.All(denied, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
    }

    [Fact]
    public async Task Conflicts_AreRejected()
    {
        var used = await CreateRoleAsync("Used");
        await ApiFactory.CreateUserAsync(admin, "user@test.local", roleId: used.Id);

        HttpResponseMessage[] conflicts =
        [
            await admin.PostAsJsonAsync("/api/roles", new RoleRequest("USED", [])),
            await admin.DeleteAsync($"/api/roles/{used.Id}"),
            await admin.PutAsJsonAsync($"/api/roles/{Role.AdminId}", new RoleRequest("Admin", [])),
            await admin.DeleteAsync($"/api/roles/{Role.AdminId}"),
        ];

        Assert.All(conflicts, r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
    }

    [Fact]
    public async Task UnknownPermission_IsRejected()
    {
        var response = await admin.PostAsJsonAsync("/api/roles", new RoleRequest("Odd", ["everything"]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesUnusedRole()
    {
        var role = await CreateRoleAsync("Temporary");

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/roles/{role.Id}")).StatusCode);

        var remaining = await admin.GetFromJsonAsync<List<RoleResponse>>("/api/roles");
        Assert.Equal([("Admin", 1), ("User", 0)], remaining!.Select(r => (r.Name, r.UserCount)));
    }

    private async Task<RoleResponse> CreateRoleAsync(string name, params string[] permissions)
    {
        var response = await admin.PostAsJsonAsync("/api/roles", new RoleRequest(name, permissions));
        return (await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<RoleResponse>())!;
    }

    private async Task<HttpClient> SignInWithRoleAsync(RoleResponse role)
    {
        await ApiFactory.CreateUserAsync(admin, "actor@test.local", roleId: role.Id);
        return await api.ClientForAsync("actor@test.local");
    }

    private static Task<HttpResponseMessage> PutUserAsync(
        HttpClient client, UserResponse user, Guid roleId, string? password = null) =>
        client.PutAsJsonAsync(
            $"/api/users/{user.Id}", new UpdateUserRequest(user.Email, user.Name, roleId, true, password));
}
