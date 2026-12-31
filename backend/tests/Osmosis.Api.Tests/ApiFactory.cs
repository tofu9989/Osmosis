using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;
using Osmosis.Api.Data;
using Osmosis.Api.Email;
using Osmosis.Api.Endpoints;

namespace Osmosis.Api.Tests;

public sealed class ApiFactory(int loginPermits = 1000) : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@test.local";
    public const string Password = "Passw0rd!";
    public const string JwtKey = "test-only-signing-key-0123456789-abcdef";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Set to a server connection string to run every test on PostgreSQL instead of SQLite.</summary>
    private static readonly string? PostgresServer = Environment.GetEnvironmentVariable("TEST_POSTGRES");

    private readonly string connectionString = PostgresServer is null
        ? $"Data Source={Guid.NewGuid():N};Mode=Memory;Cache=Shared"
        : $"{PostgresServer};Database=test_{Guid.NewGuid():N};Maximum Pool Size=5";
    private SqliteConnection? keepAlive;
    private readonly FakeEmailSender emails = new();

    public ChannelReader<MimeMessage> Emails => emails.Sent.Reader;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (PostgresServer is null)
        {
            // An in-memory SQLite database lives only as long as one connection stays open.
            keepAlive = new SqliteConnection(connectionString);
            keepAlive.Open();
        }

        builder.UseEnvironment("Testing");
        builder.UseSetting("Database:Provider", PostgresServer is null ? "Sqlite" : "Postgres");
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Jwt:Key", JwtKey);
        builder.UseSetting("Email:Host", "test");
        builder.ConfigureTestServices(services => services.AddSingleton<IEmailSender>(emails));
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
        HttpClient admin, string email, string name = "Some User", Guid? roleId = null)
    {
        var response = await admin.PostAsJsonAsync(
            "/api/users", new CreateUserRequest(email, name, Password, roleId ?? Role.UserId), Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UserResponse>(Json))!;
    }

    /// <summary>Creates a user whose role grants exactly these permissions, and signs them in.</summary>
    public async Task<(HttpClient Client, UserResponse User)> SignInWithAsync(
        HttpClient admin, string email, params string[] permissions)
    {
        var role = await (await admin.PostAsJsonAsync("/api/roles", new RoleRequest($"Role of {email}", permissions)))
            .EnsureSuccessStatusCode().Content.ReadFromJsonAsync<RoleResponse>(Json);
        var user = await CreateUserAsync(admin, email, email, role!.Id);
        return (await ClientForAsync(email), user);
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public Channel<MimeMessage> Sent { get; } = Channel.CreateUnbounded<MimeMessage>();

        public Task SendAsync(MimeMessage message, CancellationToken ct) =>
            Sent.Writer.WriteAsync(message, ct).AsTask();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && PostgresServer is not null)
        {
            using var db = new PostgresDbContext(
                new DbContextOptionsBuilder<PostgresDbContext>().UseNpgsql(connectionString).Options);
            db.Database.EnsureDeleted();
        }
        base.Dispose(disposing);
        if (disposing)
        {
            keepAlive?.Dispose();
        }
    }
}
