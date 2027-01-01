using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Osmosis.Api.Data;
using Osmosis.Api.Endpoints;

namespace Osmosis.Api.Tests;

public sealed class AccountEmailTests : IAsyncLifetime
{
    private const string NewPassword = "N3wPassw0rd!";
    private readonly ApiFactory api = new();
    private HttpClient admin = null!;

    public async Task InitializeAsync() => admin = await api.AdminClientAsync();

    public async Task DisposeAsync() => await api.DisposeAsync();

    [Theory]
    [InlineData("None")]
    [InlineData("Auto")]
    [InlineData("StartTlsWhenAvailable")]
    public void UnencryptedMail_IsRefusedAtStart_UnlessTheServerIsNamed(string security)
    {
        using var refused = api.WithWebHostBuilder(b => b.UseSetting("Email:Security", security));
        Assert.Throws<OptionsValidationException>(() => refused.CreateClient());

        using var named = api.WithWebHostBuilder(b =>
            b.UseSetting("Email:Security", security).UseSetting("Email:PlaintextHost", "TEST"));
        named.CreateClient();
    }

    [Fact]
    public async Task InvitedUser_SetsAPasswordOnce_ThenSignsIn()
    {
        var created = await admin.PostAsJsonAsync("/api/users",
            new { email = "new@test.local", name = "New", roleId = Role.UserId }, ApiFactory.Json);
        var user = await created.Content.ReadFromJsonAsync<UserResponse>(ApiFactory.Json);
        Assert.False(user!.HasPassword);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.LoginAsync("new@test.local")).StatusCode);

        var token = await ReadTokenAsync("new@test.local");
        Assert.Equal(HttpStatusCode.NoContent, (await ResetAsync(token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.LoginAsync("new@test.local", NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsync($"/api/users/{user.Id}/invite", null)).StatusCode);
    }

    [Fact]
    public async Task Reset_EndsExistingSessions()
    {
        await ApiFactory.CreateUserAsync(admin, "user@test.local");
        var session = await api.ClientForAsync("user@test.local");

        await ForgotAsync("USER@test.local");
        await ResetAsync(await ReadTokenAsync("user@test.local"));

        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.LoginAsync("user@test.local")).StatusCode);
    }

    [Fact]
    public async Task Forgot_AnswersTheSameForUnknownAccounts_AndEmailsOnlyRealOnes()
    {
        Assert.Equal(HttpStatusCode.Accepted, (await ForgotAsync("nobody@test.local")).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await ForgotAsync(ApiFactory.AdminEmail)).StatusCode);

        // Jobs run in order, so the first email proves the unknown address produced none.
        await ReadTokenAsync(ApiFactory.AdminEmail);
    }

    [Fact]
    public async Task ChangingTheEmailAddress_InvalidatesLinksSentToTheOldOne()
    {
        var user = await ApiFactory.CreateUserAsync(admin, "old@test.local");
        await ForgotAsync("old@test.local");
        var token = await ReadTokenAsync("old@test.local");

        await admin.PutAsJsonAsync($"/api/users/{user.Id}",
            new UpdateUserRequest("moved@test.local", user.Name, Role.UserId, true), ApiFactory.Json);

        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(token)).StatusCode);
    }

    private Task<HttpResponseMessage> ForgotAsync(string email) =>
        api.CreateClient().PostAsJsonAsync("/api/auth/forgot-password", new { email });

    private Task<HttpResponseMessage> ResetAsync(string token) =>
        api.CreateClient().PostAsJsonAsync("/api/auth/reset-password", new { token, newPassword = NewPassword });

    private async Task<string> ReadTokenAsync(string recipient)
    {
        var message = await api.Emails.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(recipient, message.To.Mailboxes.Single().Address);
        return Regex.Match(message.TextBody!, "/reset-password#(\\S+)").Groups[1].Value;
    }
}
