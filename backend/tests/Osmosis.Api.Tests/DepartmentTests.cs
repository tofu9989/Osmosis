using System.Net;
using System.Net.Http.Json;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;
using Osmosis.Api.Endpoints;

namespace Osmosis.Api.Tests;

public sealed class DepartmentTests : IAsyncLifetime
{
    private readonly ApiFactory api = new();
    private HttpClient admin = null!;

    public async Task InitializeAsync() => admin = await api.AdminClientAsync();

    public async Task DisposeAsync() => await api.DisposeAsync();

    [Fact]
    public async Task Deleting_a_department_or_its_head_keeps_everyone_else()
    {
        var head = await ApiFactory.CreateUserAsync(admin, "head@test.local", "Head");
        await CreateAsync("Sales", head.Id);
        var sales = Assert.Single(await ListAsync(admin));
        var member = await ApiFactory.CreateUserAsync(admin, "member@test.local", "Member");
        await MoveAsync(member, sales.Id);

        sales = Assert.Single(await ListAsync(admin));
        Assert.Equal(("Head", 1), (sales.HeadName, sales.MemberCount));

        await admin.DeleteAsync($"/api/users/{head.Id}");
        Assert.Null(Assert.Single(await ListAsync(admin)).HeadId);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/departments/{sales.Id}")).StatusCode);
        var kept = await admin.GetFromJsonAsync<UserResponse>($"/api/users/{member.Id}", ApiFactory.Json);
        Assert.Null(kept!.Department);
    }

    [Fact]
    public async Task Users_can_be_filtered_by_department()
    {
        await CreateAsync("Sales");
        var sales = Assert.Single(await ListAsync(admin));
        await MoveAsync(await ApiFactory.CreateUserAsync(admin, "member@test.local"), sales.Id);

        var page = await admin.GetFromJsonAsync<PagedResponse<UserResponse>>(
            $"/api/users?departmentId={sales.Id}", ApiFactory.Json);

        Assert.Equal("Sales", Assert.Single(page!.Items).Department!.Name);
    }

    [Fact]
    public async Task Rejects_duplicate_names_and_unknown_references()
    {
        await CreateAsync("Sales");
        var user = await ApiFactory.CreateUserAsync(admin, "member@test.local");

        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsJsonAsync("/api/departments", new DepartmentRequest("SALES"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/departments", new DepartmentRequest("IT", Guid.NewGuid()))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PutUserAsync(user, Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task Managing_a_head_requires_permission_to_decide_approvals()
    {
        var head = await ApiFactory.CreateUserAsync(admin, "head@test.local");
        var invited = await (await admin.PostAsJsonAsync(
            "/api/users", new CreateUserRequest("invited@test.local", "Invited", Role.UserId), ApiFactory.Json))
            .Content.ReadFromJsonAsync<UserResponse>(ApiFactory.Json);
        var member = await ApiFactory.CreateUserAsync(admin, "member@test.local");
        var (manager, self) = await api.SignInWithAsync(admin, "manager@test.local", Permissions.UsersManage);
        var (approver, _) = await api.SignInWithAsync(
            admin, "approver@test.local", Permissions.UsersManage, Permissions.ApprovalsManage);
        await CreateAsync("Sales", head.Id);
        await CreateAsync("IT", invited!.Id);
        await CreateAsync("HR", self.Id);

        HttpResponseMessage[] refused =
        [
            await ResetPasswordAsync(manager, head),
            await manager.PostAsync($"/api/users/{head.Id}/reset-two-factor", null),
            await manager.PostAsync($"/api/users/{invited.Id}/invite", null),
            await manager.DeleteAsync($"/api/users/{head.Id}"),
        ];
        Assert.All(refused, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));

        Assert.Equal(HttpStatusCode.OK, (await ResetPasswordAsync(manager, member)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ResetPasswordAsync(approver, head)).StatusCode);
        var rename = new UpdateUserRequest(self.Email, "Renamed", self.Role.Id, true);
        Assert.Equal(HttpStatusCode.OK, (await manager.PutAsJsonAsync($"/api/users/{self.Id}", rename)).StatusCode);
    }

    [Fact]
    public async Task Changing_a_head_requires_permission_to_decide_approvals()
    {
        var head = await ApiFactory.CreateUserAsync(admin, "head@test.local");
        var other = await ApiFactory.CreateUserAsync(admin, "other@test.local");
        var (manager, self) = await api.SignInWithAsync(
            admin, "manager@test.local", Permissions.UsersManage, Permissions.DepartmentsManage);
        var (approver, _) = await api.SignInWithAsync(
            admin, "approver@test.local", Permissions.DepartmentsManage, Permissions.ApprovalsManage);
        await CreateAsync("Sales", head.Id);
        var url = $"/api/departments/{Assert.Single(await ListAsync(admin)).Id}";

        HttpResponseMessage[] refused =
        [
            await manager.PostAsJsonAsync("/api/departments", new DepartmentRequest("IT", other.Id)),
            await manager.PutAsJsonAsync(url, new DepartmentRequest("Sales", self.Id)),
            await manager.PutAsJsonAsync(url, new DepartmentRequest("Sales")),
        ];
        Assert.All(refused, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
        Assert.Equal(head.Id, Assert.Single(await ListAsync(admin)).HeadId);

        Assert.Equal(HttpStatusCode.Created,
            (await manager.PostAsJsonAsync("/api/departments", new DepartmentRequest("IT"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await approver.PutAsJsonAsync(url, new DepartmentRequest("Sales", other.Id))).StatusCode);

        var deactivate = new UpdateUserRequest(other.Email, other.Name, other.Role.Id, false);
        (await admin.PutAsJsonAsync($"/api/users/{other.Id}", deactivate)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent,
            (await manager.PutAsJsonAsync(url, new DepartmentRequest("Sales TH", other.Id))).StatusCode);
    }

    [Fact]
    public async Task Heads_cannot_add_members_without_permission_to_decide_approvals()
    {
        var member = await ApiFactory.CreateUserAsync(admin, "member@test.local");
        var outsider = await ApiFactory.CreateUserAsync(admin, "outsider@test.local");
        var (head, self) = await api.SignInWithAsync(admin, "head@test.local", Permissions.UsersManage);
        var (approver, approverSelf) = await api.SignInWithAsync(
            admin, "approver@test.local", Permissions.UsersManage, Permissions.ApprovalsManage);
        await CreateAsync("Sales", self.Id);
        await CreateAsync("IT", approverSelf.Id);
        var departments = await ListAsync(admin);
        var sales = departments.Single(d => d.Name == "Sales").Id;
        var it = departments.Single(d => d.Name == "IT").Id;
        await MoveAsync(member, sales);

        Assert.Equal(HttpStatusCode.Forbidden, (await PutUserAsync(head, outsider, sales)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CreateUserAsync(head, "new@test.local", sales)).StatusCode);
        var import = await head.PostAsync("/api/users/import",
            new StringContent("email,name,role,department\nnew@test.local,New,User,Sales\n"));
        Assert.Equal(HttpStatusCode.BadRequest, import.StatusCode);
        Assert.Contains("permissions you do not have", await import.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, (await PutUserAsync(head, member with { Name = "Renamed" }, sales)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PutUserAsync(head, self, sales)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PutUserAsync(head, outsider, it)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await CreateUserAsync(approver, "new@test.local", it)).StatusCode);
    }

    [Fact]
    public async Task Without_permission_departments_can_be_read_but_not_changed()
    {
        await CreateAsync("Sales");
        await ApiFactory.CreateUserAsync(admin, "plain@test.local");
        var plain = await api.ClientForAsync("plain@test.local");

        Assert.Single(await ListAsync(plain));
        Assert.Equal(HttpStatusCode.Forbidden,
            (await plain.PostAsJsonAsync("/api/departments", new DepartmentRequest("IT"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await plain.GetAsync("/api/people")).StatusCode);
    }

    private static Task<HttpResponseMessage> ResetPasswordAsync(HttpClient client, UserResponse user) => client.PutAsJsonAsync(
        $"/api/users/{user.Id}", new UpdateUserRequest(user.Email, user.Name, user.Role.Id, true, "N3wPassword!"));

    private async Task CreateAsync(string name, Guid? headId = null) =>
        (await admin.PostAsJsonAsync("/api/departments", new DepartmentRequest(name, headId))).EnsureSuccessStatusCode();

    private static async Task<List<DepartmentResponse>> ListAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<DepartmentResponse>>("/api/departments", ApiFactory.Json))!;

    private async Task MoveAsync(UserResponse user, Guid departmentId) =>
        (await PutUserAsync(user, departmentId)).EnsureSuccessStatusCode();

    private Task<HttpResponseMessage> PutUserAsync(UserResponse user, Guid departmentId) =>
        PutUserAsync(admin, user, departmentId);

    private static Task<HttpResponseMessage> PutUserAsync(HttpClient client, UserResponse user, Guid departmentId) =>
        client.PutAsJsonAsync($"/api/users/{user.Id}",
            new UpdateUserRequest(user.Email, user.Name, user.Role.Id, true, null, departmentId));

    private static Task<HttpResponseMessage> CreateUserAsync(HttpClient client, string email, Guid departmentId) =>
        client.PostAsJsonAsync("/api/users",
            new CreateUserRequest(email, "New", Role.UserId, "N3wPassword!", true, departmentId), ApiFactory.Json);
}
