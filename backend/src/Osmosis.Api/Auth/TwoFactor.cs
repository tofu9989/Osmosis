using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Osmosis.Api.Data;

namespace Osmosis.Api.Auth;

public enum CodeResult { Wrong, Locked, App, Recovery }

public class TwoFactor(AppDbContext db, TimeProvider clock)
{
    private const int MaxFailures = 5;
    private const int RecoveryCodeCount = 10;
    private static readonly TimeSpan Lockout = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Checks a code from the app or, once two-factor is on, a recovery code. Each works once. The attempt is
    /// counted before the code is checked, so parallel guesses cannot get past the limit.
    /// </summary>
    public async Task<CodeResult> VerifyAsync(User user, string code, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var utcNow = now.UtcDateTime;
        DateTime? lockedUntil = utcNow + Lockout;
        var account = db.Users.Where(u => u.Id == user.Id);

        var allowed = await account
            .Where(u => u.TotpLockedUntil == null || u.TotpLockedUntil <= utcNow)
            .ExecuteUpdateAsync(set => set
                .SetProperty(u => u.TotpLockedUntil, u => u.TotpFailures + 1 >= MaxFailures ? lockedUntil : null)
                .SetProperty(u => u.TotpFailures, u => u.TotpFailures + 1 >= MaxFailures ? 0 : u.TotpFailures + 1), ct);
        if (allowed == 0)
        {
            return CodeResult.Locked;
        }

        code = Normalize(code);
        if (user.TotpSecret is { } secret && Totp.FindStep(secret, code, now) is { } step)
        {
            var accepted = await account.Where(u => u.TotpLastStep < step).ExecuteUpdateAsync(set => set
                .SetProperty(u => u.TotpLastStep, step)
                .SetProperty(u => u.TotpFailures, 0)
                .SetProperty(u => u.TotpLockedUntil, (DateTime?)null), ct);
            return accepted == 1 ? CodeResult.App : CodeResult.Wrong;
        }

        var hash = Hash(code);
        if (await db.RecoveryCodes.Where(c => c.UserId == user.Id && c.CodeHash == hash).ExecuteDeleteAsync(ct) == 1)
        {
            await account.ExecuteUpdateAsync(set => set
                .SetProperty(u => u.TotpFailures, 0)
                .SetProperty(u => u.TotpLockedUntil, (DateTime?)null), ct);
            return CodeResult.Recovery;
        }
        return CodeResult.Wrong;
    }

    /// <summary>Stores new recovery codes with the caller's save and returns them; they cannot be shown again.</summary>
    public List<string> AddRecoveryCodes(User user)
    {
        var codes = new List<string>();
        for (var i = 0; i < RecoveryCodeCount; i++)
        {
            var code = Totp.ToBase32(RandomNumberGenerator.GetBytes(10));
            db.RecoveryCodes.Add(new RecoveryCode { UserId = user.Id, CodeHash = Hash(code) });
            codes.Add(string.Join('-', code.Chunk(4).Select(part => new string(part))));
        }
        return codes;
    }

    /// <summary>Turns two-factor off with the caller's save.</summary>
    public async Task RemoveAsync(User user, CancellationToken ct)
    {
        user.TotpEnabled = false;
        user.TotpSecret = null;
        db.RecoveryCodes.RemoveRange(await db.RecoveryCodes.Where(c => c.UserId == user.Id).ToListAsync(ct));
    }

    private static string Normalize(string code) =>
        code.Replace("-", "").Replace(" ", "").ToUpperInvariant();

    private static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
}
