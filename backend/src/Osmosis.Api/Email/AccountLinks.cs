using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MimeKit;
using Osmosis.Api.Data;

namespace Osmosis.Api.Email;

/// <summary>Emails single-use links that let someone set a password.</summary>
public class AccountLinks(
    AppDbContext db,
    BackgroundJobs jobs,
    TimeProvider clock,
    IOptions<EmailOptions> email,
    IConfiguration config)
{
    private static readonly TimeSpan ResetLifetime = TimeSpan.FromHours(1);
    private static readonly TimeSpan InviteLifetime = TimeSpan.FromDays(7);
    private static readonly TimeSpan ResetCooldown = TimeSpan.FromMinutes(1);

    public bool CanSend => email.Value.IsConfigured;

    /// <summary>Adds an invite to the unit of work. Send the result once it has been saved.</summary>
    public async Task<MimeMessage> PrepareInviteAsync(User user, CancellationToken ct)
    {
        var url = await IssueAsync(user, InviteLifetime, ct);
        return Compose(user, "คำเชิญเข้าใช้งาน Osmosis / Your Osmosis invitation", $"""
            สวัสดี {user.Name}

            คุณได้รับเชิญให้ใช้งาน Osmosis ตั้งรหัสผ่านได้ที่ลิงก์นี้ภายใน 7 วัน:
            {url}

            Hello {user.Name},

            You have been invited to Osmosis. Set your password within 7 days using the link above.
            """);
    }

    public void Send(MimeMessage message) =>
        jobs.Enqueue((services, ct) => services.GetRequiredService<IEmailSender>().SendAsync(message, ct));

    /// <summary>
    /// Looks the account up after the response is sent, so timing does not reveal whether it exists.
    /// </summary>
    public void RequestReset(string address) => jobs.Enqueue((services, ct) =>
        services.GetRequiredService<AccountLinks>().SendResetAsync(address, ct));

    /// <summary>Returns the token when it is valid and its user may still sign in.</summary>
    public async Task<AccountToken?> FindAsync(string token, CancellationToken ct)
    {
        var hash = Hash(token);
        var now = clock.GetUtcNow().UtcDateTime;
        return await db.AccountTokens.Include(t => t.User)
            .SingleOrDefaultAsync(t => t.TokenHash == hash && t.ExpiresAt > now && t.User.IsActive, ct);
    }

    /// <summary>Invalidates an outstanding link, for example because the address it went to has changed.</summary>
    public Task RevokeAsync(Guid userId, CancellationToken ct) =>
        db.AccountTokens.Where(t => t.UserId == userId).ExecuteDeleteAsync(ct);

    private async Task SendResetAsync(string address, CancellationToken ct)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == address && u.IsActive, ct);
        var cutoff = clock.GetUtcNow().UtcDateTime - ResetCooldown;
        if (user is null || !CanSend
            || await db.AccountTokens.AnyAsync(t => t.UserId == user.Id && t.CreatedAt > cutoff, ct))
        {
            return;
        }

        var url = await IssueAsync(user, ResetLifetime, ct);
        await db.SaveChangesAsync(ct);
        Send(Compose(user, "ตั้งรหัสผ่าน Osmosis ใหม่ / Reset your Osmosis password", $"""
            สวัสดี {user.Name}

            ตั้งรหัสผ่านใหม่ได้ที่ลิงก์นี้ภายใน 1 ชั่วโมง:
            {url}

            หากคุณไม่ได้ขอ ไม่ต้องทำอะไร รหัสผ่านเดิมยังใช้ได้ตามปกติ

            Hello {user.Name},

            Use the link above within 1 hour to set a new password.
            If you did not ask for this, ignore this email; your password has not changed.
            """));
    }

    private async Task<string> IssueAsync(User user, TimeSpan lifetime, CancellationToken ct)
    {
        var secret = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var token = await db.AccountTokens.FindAsync([user.Id], ct);
        if (token is null)
        {
            token = new AccountToken { User = user, TokenHash = "" };
            db.AccountTokens.Add(token);
        }
        token.TokenHash = Hash(secret);
        token.CreatedAt = clock.GetUtcNow().UtcDateTime;
        token.ExpiresAt = token.CreatedAt + lifetime;

        // The fragment never reaches a server, which keeps the secret out of access logs.
        return $"{config["App:PublicUrl"]?.TrimEnd('/')}/reset-password#{secret}";
    }

    private static MimeMessage Compose(User user, string subject, string body)
    {
        var message = new MimeMessage { Subject = subject, Body = new TextPart("plain") { Text = body } };
        message.To.Add(new MailboxAddress(user.Name, user.Email));
        return message;
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
