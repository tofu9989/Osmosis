using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Osmosis.Api.Data;
using Osmosis.Api.Endpoints;

namespace Osmosis.Api.Tests;

public sealed class ApiFactory(int loginPermits = 1000) : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@test.local";
    public const string Password = "Passw0rd!";
    public const string JwtKey = "test-only-signing-key-0123456789-abcdef";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string connectionString = $"Data Source={Guid.NewGuid():N};Mode=Memory;Cache=Shared";
    private SqliteConnection? keepAlive;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // An in-memory SQLite database lives only as long as one connection stays open.
        keepAlive = new SqliteConnection(connectionString);
        keepAlive.Open();

        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Jwt:Key", JwtKey);
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", Password);
        builder.UseSetting("RateLimiting:LoginPermitsPerMinute", loginPermits.ToString());
    }

    public Task<HttpResponseMessage> LoginAsync(string email, string password = Password) =>
        CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password });

    public async Task<HttpClient> ClientForAsync(string email, string password = Password)
    {
        var login = await (await LoginAsync(email, password)).EnsureSuccessStatusCode()
            .Content.ReadFromJsonAsync<LoginResponse>(Json);
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
        return client;
    }

    public Task<HttpClient> AdminClientAsync() => ClientForAsync(AdminEmail);

    public static async Task<UserResponse> CreateUserAsync(
        HttpClient admin, string email, string name = "Some User", UserRole role = UserRole.User)
    {
        var response = await admin.PostAsJsonAsync(
            "/api/users", new CreateUserRequest(email, name, Password, role), Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UserResponse>(Json))!;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            keepAlive?.Dispose();
        }
    }
}
