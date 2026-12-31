using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;
using Osmosis.Api.Endpoints;

namespace Osmosis.Api.Tests;

public sealed class AuthTests : IDisposable
{
    private readonly ApiFactory api = new();

    public void Dispose() => api.Dispose();

    [Fact]
    public async Task Login_IsCaseInsensitiveOnEmail_AndTokenGrantsAccess()
    {
        var client = await api.ClientForAsync(ApiFactory.AdminEmail.ToUpperInvariant());

        var me = await client.GetFromJsonAsync<UserResponse>("/api/auth/me", ApiFactory.Json);

        Assert.Equal(ApiFactory.AdminEmail, me!.Email);
        Assert.Equal(UserRole.Admin, me.Role);
        Assert.NotNull(me.LastLoginAt);
    }

    [Theory]
    [InlineData(ApiFactory.AdminEmail, "wrong-password", HttpStatusCode.Unauthorized)]
    [InlineData("nobody@test.local", ApiFactory.Password, HttpStatusCode.Unauthorized)]
    [InlineData("not-an-email", ApiFactory.Password, HttpStatusCode.BadRequest)]
    public async Task Login_RejectsBadCredentials(string email, string password, HttpStatusCode expected)
    {
        var response = await api.LoginAsync(email, password);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Me_RequiresToken()
    {
        var response = await api.CreateClient().GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("a-different-signing-key-0123456789-abcdef", 0)]
    [InlineData(ApiFactory.JwtKey, -120)]
    public async Task Me_RejectsForgedOrExpiredToken(string key, int issuedMinutesAgo)
    {
        var admin = await api.AdminClientAsync();
        var me = await admin.GetFromJsonAsync<UserResponse>("/api/auth/me", ApiFactory.Json);
        var tokens = new TokenService(
            Options.Create(new JwtOptions { Issuer = "osmosis-api", Audience = "osmosis-web", Key = key }),
            new ShiftedClock(TimeSpan.FromMinutes(issuedMinutesAgo)));
        var token = tokens.Create(new User { Id = me!.Id, Email = me.Email, Name = me.Name, Role = UserRole.Admin });

        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Value);
        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(
            issuedMinutesAgo == 0 ? "signature" : "expired",
            response.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task Login_IsRateLimited()
    {
        using var limited = new ApiFactory(loginPermits: 2);
        await limited.LoginAsync(ApiFactory.AdminEmail, "wrong");
        await limited.LoginAsync(ApiFactory.AdminEmail, "wrong");

        var response = await limited.LoginAsync(ApiFactory.AdminEmail);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    private sealed class ShiftedClock(TimeSpan offset) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + offset;
    }
}
