using System.Net;
using System.Net.Http.Json;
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

    private async Task CreateAsync(string name, Guid? headId = null) =>
        (await admin.PostAsJsonAsync("/api/departments", new DepartmentRequest(name, headId))).EnsureSuccessStatusCode();

    private static async Task<List<DepartmentResponse>> ListAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<DepartmentResponse>>("/api/departments", ApiFactory.Json))!;

    private async Task MoveAsync(UserResponse user, Guid departmentId) =>
        (await PutUserAsync(user, departmentId)).EnsureSuccessStatusCode();

    private Task<HttpResponseMessage> PutUserAsync(UserResponse user, Guid departmentId) => admin.PutAsJsonAsync(
        $"/api/users/{user.Id}", new UpdateUserRequest(user.Email, user.Name, Role.UserId, true, null, departmentId));
}
