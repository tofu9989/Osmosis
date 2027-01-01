using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;
using Osmosis.Api.Endpoints;

namespace Osmosis.Api.Tests;

public sealed class TwoFactorTests : IAsyncLifetime
{
    private const string Email = "jane@test.local";
    private readonly ApiFactory api = new();
    private HttpClient admin = null!;
    private UserResponse jane = null!;

    public async Task InitializeAsync()
    {
        admin = await api.AdminClientAsync();
        jane = await ApiFactory.CreateUserAsync(admin, Email);
    }

    public async Task DisposeAsync() => await api.DisposeAsync();

    [Theory] // RFC 6238, appendix B (last six digits)
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(20000000000, "353130")]
    public void Codes_match_the_published_test_vectors(long time, string expected) =>
        Assert.Equal(expected, Totp.Compute(
            Encoding.ASCII.GetBytes("12345678901234567890"), Totp.StepAt(DateTimeOffset.FromUnixTimeSeconds(time))));

    [Fact]
    public void Base32_matches_the_published_test_vector() => // RFC 4648
        Assert.Equal("MZXW6YTBOI", Totp.ToBase32("foobar"u8));

    [Fact]
    public async Task Sign_in_needs_a_fresh_code_once_two_factor_is_on()
    {
        var (secret, _, used) = await TurnOnAsync();

        var withoutCode = await SignInAsync(null);
        Assert.Equal(HttpStatusCode.Unauthorized, withoutCode.StatusCode);
        var problem = await withoutCode.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("twoFactorRequired").GetBoolean());

        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(used)).StatusCode);

        var next = CodeAt(secret, 1);
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(next)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(next)).StatusCode);
    }

    [Fact]
    public async Task A_wrong_password_does_not_reveal_that_two_factor_is_on()
    {
        await TurnOnAsync();

        var response = await api.LoginAsync(Email, "wrong-password");

        Assert.DoesNotContain("twoFactorRequired", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_recovery_code_works_once()
    {
        var (_, codes, _) = await TurnOnAsync();

        Assert.Equal(10, codes.Distinct().Count());
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(codes[0].ToLowerInvariant())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(codes[0])).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(codes[1])).StatusCode);
    }

    [Fact]
    public async Task Five_wrong_codes_lock_out_even_a_correct_one()
    {
        var (_, codes, _) = await TurnOnAsync();

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SignInAsync("not-a-code")));

        var response = await SignInAsync(codes[0]);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("Too many wrong codes", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Setup_needs_the_password()
    {
        var client = await api.ClientForAsync(Email);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(client, "setup", new { password = "wrong" })).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Turning_off_needs_the_password_and_a_fresh_code(bool useRecoveryCode)
    {
        var client = await api.ClientForAsync(Email);
        var (secret, codes, used) = await TurnOnAsync();
        var fresh = useRecoveryCode ? codes[0] : CodeAt(secret, 1);

        HttpResponseMessage[] refused =
        [
            await DisableAsync(client, "wrong", fresh),
            await DisableAsync(client, ApiFactory.Password, null),
            await DisableAsync(client, ApiFactory.Password, used),
        ];
        Assert.All(refused, r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(null)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await DisableAsync(client, ApiFactory.Password, fresh)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(null)).StatusCode);
    }

    [Fact]
    public async Task Wrong_codes_when_turning_off_lock_out_even_a_correct_one()
    {
        var client = await api.ClientForAsync(Email);
        var (_, codes, _) = await TurnOnAsync();

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => DisableAsync(client, ApiFactory.Password, "not-a-code")));

        var response = await DisableAsync(client, ApiFactory.Password, codes[0]);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Too many wrong codes", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task An_unconfirmed_setup_does_not_affect_sign_in()
    {
        var client = await api.ClientForAsync(Email);
        await PostAsync(client, "setup", new { password = ApiFactory.Password });

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(client, "enable", new { code = "abc" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(null)).StatusCode);
    }

    [Fact]
    public async Task An_admin_can_reset_someone_else_but_not_themselves()
    {
        await TurnOnAsync();
        var me = await admin.GetFromJsonAsync<UserResponse>("/api/auth/me", ApiFactory.Json);

        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsync($"/api/users/{me!.Id}/reset-two-factor", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await admin.PostAsync($"/api/users/{jane.Id}/reset-two-factor", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(null)).StatusCode);
    }

    private async Task<(string Secret, IReadOnlyList<string> Codes, string UsedCode)> TurnOnAsync()
    {
        var client = await api.ClientForAsync(Email);
        var setup = await (await PostAsync(client, "setup", new { password = ApiFactory.Password }))
            .Content.ReadFromJsonAsync<TwoFactorSetupResponse>(ApiFactory.Json);
        var code = CodeAt(setup!.Secret, 0);
        var enabled = await PostAsync(client, "enable", new { code });
        enabled.EnsureSuccessStatusCode();
        var codes = await enabled.Content.ReadFromJsonAsync<RecoveryCodesResponse>(ApiFactory.Json);
        return (setup.Secret, codes!.Codes, code);
    }

    private static string CodeAt(string base32, int stepOffset)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = string.Concat(base32.Select(c => Convert.ToString(alphabet.IndexOf(c), 2).PadLeft(5, '0')));
        var secret = bits.Chunk(8).Where(b => b.Length == 8).Select(b => Convert.ToByte(new string(b), 2)).ToArray();
        return Totp.Compute(secret, Totp.StepAt(DateTimeOffset.UtcNow) + stepOffset);
    }

    private Task<HttpResponseMessage> SignInAsync(string? code) => api.CreateClient().PostAsJsonAsync(
        "/api/auth/login", new { email = Email, password = ApiFactory.Password, code });

    private static Task<HttpResponseMessage> DisableAsync(HttpClient client, string password, string? code) =>
        PostAsync(client, "disable", new { password, code });

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string action, object body) =>
        client.PostAsJsonAsync($"/api/auth/two-factor/{action}", body);
}
