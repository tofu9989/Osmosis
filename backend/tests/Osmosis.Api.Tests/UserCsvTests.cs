using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Osmosis.Api.Data;
using Osmosis.Api.Endpoints;

namespace Osmosis.Api.Tests;

public sealed class UserCsvTests : IAsyncLifetime
{
    private readonly ApiFactory api = new();
    private HttpClient admin = null!;

    public async Task InitializeAsync() => admin = await api.AdminClientAsync();

    public async Task DisposeAsync() => await api.DisposeAsync();

    [Fact]
    public async Task Import_CreatesAndInvitesEveryUser()
    {
        await admin.PostAsJsonAsync("/api/departments", new DepartmentRequest("Sales"));

        var response = await ImportAsync(admin, "\uFEFFEmail,Name,Role,Department\nA@test.local,สมชาย,user,sales\nb@test.local,\"B, Jr\",User,\n");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var users = await UsersAsync();
        Assert.Contains(users, u => u is { Email: "a@test.local", Name: "สมชาย", HasPassword: false, Department.Name: "Sales" });
        Assert.Contains(users, u => u.Name == "B, Jr");
        var invite = await api.Emails.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal("a@test.local", invite.To.Mailboxes.Single().Address);
    }

    [Fact]
    public async Task Import_CreatesNobody_WhenAnyRowIsWrong()
    {
        var response = await ImportAsync(admin,
            $"email,name,role\nok@test.local,Ok,User\nbad,Bad,User\nOK@test.local,Twice,User\n{ApiFactory.AdminEmail},Taken,User\nx@test.local,X,Nope\n");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var rows = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rows");
        Assert.Equal([3, 4, 5, 6], rows.EnumerateArray().Select(r => r.GetProperty("line").GetInt32()));
        Assert.Single(await UsersAsync());
    }

    [Fact]
    public async Task Import_CannotGrantPermissionsTheImporterLacks()
    {
        var role = await (await admin.PostAsJsonAsync("/api/roles",
            new RoleRequest("HR", ["users.manage"]), ApiFactory.Json)).Content.ReadFromJsonAsync<RoleResponse>(ApiFactory.Json);
        await ApiFactory.CreateUserAsync(admin, "hr@test.local", roleId: role!.Id);

        var response = await ImportAsync(
            await api.ClientForAsync("hr@test.local"), "email,name,role\nevil@test.local,Evil,Admin\n");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("name,role\nA,User\n")]
    [InlineData("email,name,role\n")]
    [InlineData("")]
    public async Task Import_RejectsUnusableFiles(string csv) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await ImportAsync(admin, csv)).StatusCode);

    [Fact]
    public async Task Import_RejectsOtherEncodings()
    {
        byte[] thaiAnsi = [.. "email,name,role\na@test.local,"u8, 0xCA, 0xC1, .. ",User\n"u8];

        var response = await admin.PostAsync("/api/users/import", new ByteArrayContent(thaiAnsi));

        Assert.Contains("UTF-8", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Export_AppliesFilters_AndDefusesFormulas()
    {
        await ApiFactory.CreateUserAsync(admin, "x@test.local", "=1+1");

        var csv = Encoding.UTF8.GetString(await admin.GetByteArrayAsync($"/api/users/export?roleId={Role.UserId}"));

        Assert.StartsWith("\uFEFFemail,name,role,department,status", csv);
        Assert.Contains("'=1+1", csv);
        Assert.DoesNotContain(ApiFactory.AdminEmail, csv);
    }

    private static Task<HttpResponseMessage> ImportAsync(HttpClient client, string csv) =>
        client.PostAsync("/api/users/import", new StringContent(csv, Encoding.UTF8, "text/csv"));

    private async Task<IReadOnlyList<UserResponse>> UsersAsync() =>
        (await admin.GetFromJsonAsync<PagedResponse<UserResponse>>("/api/users", ApiFactory.Json))!.Items;
}