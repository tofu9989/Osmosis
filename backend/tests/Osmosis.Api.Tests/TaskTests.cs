using System.Net;
using System.Net.Http.Json;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;
using Osmosis.Api.Endpoints;

namespace Osmosis.Api.Tests;

public sealed class TaskTests : IAsyncLifetime
{
    private readonly ApiFactory api = new();
    private HttpClient admin = null!;
    private HttpClient manager = null!;
    private HttpClient jane = null!;
    private UserResponse janeUser = null!;
    private UserResponse bob = null!;

    public async Task InitializeAsync()
    {
        admin = await api.AdminClientAsync();
        (manager, _) = await api.SignInWithAsync(admin, "manager@test.local", Permissions.TasksManage);
        (jane, janeUser) = await api.SignInWithAsync(admin, "jane@test.local");
        bob = await ApiFactory.CreateUserAsync(admin, "bob@test.local");
    }

    public async Task DisposeAsync() => await api.DisposeAsync();

    [Fact]
    public async Task People_see_only_their_own_tasks_and_managers_see_all()
    {
        await CreateAsync(manager, "For Bob", bob.Id);
        await CreateAsync(manager, "For Jane", janeUser.Id);
        await CreateAsync(jane, "Jane's own", janeUser.Id);

        Assert.Equal(["For Jane", "Jane's own"], (await ListAsync(jane)).Select(t => t.Title).Order());
        Assert.Equal(3, (await ListAsync(manager)).Count);
        Assert.Empty(await ListAsync(manager, "?mine=true"));
    }

    [Fact]
    public async Task An_assignee_can_change_the_status_but_not_the_task()
    {
        await CreateAsync(manager, "For Jane", janeUser.Id);
        var task = Assert.Single(await ListAsync(jane));
        Assert.False(task.CanEdit);

        Assert.Equal(HttpStatusCode.NoContent, (await SetStatusAsync(jane, task.Id, "inProgress")).StatusCode);
        Assert.Equal(TaskItemStatus.InProgress, Assert.Single(await ListAsync(jane)).Status);

        Assert.Equal(HttpStatusCode.Forbidden,
            (await jane.PutAsJsonAsync($"/api/tasks/{task.Id}", new TaskRequest("Easier", janeUser.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await jane.DeleteAsync($"/api/tasks/{task.Id}")).StatusCode);
    }

    [Fact]
    public async Task Other_peoples_tasks_look_like_they_do_not_exist()
    {
        await CreateAsync(manager, "For Bob", bob.Id);
        var id = Assert.Single(await ListAsync(manager)).Id;

        HttpResponseMessage[] hidden =
        [
            await SetStatusAsync(jane, id, "done"),
            await jane.PutAsJsonAsync($"/api/tasks/{id}", new TaskRequest("Mine now", janeUser.Id)),
            await jane.DeleteAsync($"/api/tasks/{id}"),
        ];

        Assert.All(hidden, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
    }

    [Fact]
    public async Task Only_managers_assign_work_to_others_and_only_to_active_users()
    {
        await CreateAsync(jane, "Jane's own", janeUser.Id);
        var id = Assert.Single(await ListAsync(jane)).Id;

        Assert.Equal(HttpStatusCode.Forbidden,
            (await jane.PostAsJsonAsync("/api/tasks", new TaskRequest("Do it", bob.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await jane.PutAsJsonAsync($"/api/tasks/{id}", new TaskRequest("Do it", bob.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await manager.PostAsJsonAsync("/api/tasks", new TaskRequest("Do it", Guid.NewGuid()))).StatusCode);
    }

    [Fact]
    public async Task Overdue_tasks_come_first_and_finished_ones_are_never_overdue()
    {
        var past = new DateOnly(2020, 1, 1);
        await CreateAsync(jane, "Someday", janeUser.Id);
        await CreateAsync(jane, "Late", janeUser.Id, past);
        await CreateAsync(jane, "Finished", janeUser.Id, past);
        var finished = (await ListAsync(jane)).Single(t => t.Title == "Finished");
        await SetStatusAsync(jane, finished.Id, "done");

        var tasks = await ListAsync(jane);

        Assert.Equal([("Late", true), ("Someday", false), ("Finished", false)], tasks.Select(t => (t.Title, t.IsOverdue)));
        Assert.Equal("Finished", Assert.Single(await ListAsync(jane, "?status=done")).Title);
    }

    [Fact]
    public async Task Deleting_a_user_keeps_their_tasks_unassigned()
    {
        await CreateAsync(manager, "For Bob", bob.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/users/{bob.Id}")).StatusCode);

        Assert.Null(Assert.Single(await ListAsync(manager)).AssigneeId);
    }

    private static async Task CreateAsync(HttpClient client, string title, Guid assigneeId, DateOnly? due = null) =>
        (await client.PostAsJsonAsync("/api/tasks", new TaskRequest(title, assigneeId, null, due))).EnsureSuccessStatusCode();

    private static Task<HttpResponseMessage> SetStatusAsync(HttpClient client, Guid id, string status) =>
        client.PutAsJsonAsync($"/api/tasks/{id}/status", new { status });

    private static async Task<IReadOnlyList<TaskResponse>> ListAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<PagedResponse<TaskResponse>>($"/api/tasks{query}", ApiFactory.Json))!.Items;
}
