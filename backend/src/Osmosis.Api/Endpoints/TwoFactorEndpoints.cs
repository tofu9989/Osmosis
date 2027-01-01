using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Osmosis.Api.Audit;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;

namespace Osmosis.Api.Endpoints;

public static class TwoFactorEndpoints
{
    private const string Issuer = "Osmosis";

    public static void MapTwoFactorEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth/two-factor")
            .RequireAuthorization()
            .RequireRateLimiting(AuthEndpoints.LoginRateLimit);
        group.MapPost("/setup", SetupAsync);
        group.MapPost("/enable", EnableAsync);
        group.MapPost("/disable", DisableAsync);

        app.MapPost("/api/users/{id:guid}/reset-two-factor", ResetAsync).RequireAuthorization(Permissions.UsersManage);
    }

    /// <summary>Issues a new secret. Sign-in does not ask for codes until one has been confirmed.</summary>
    private static async Task<Results<Ok<TwoFactorSetupResponse>, ValidationProblem, ProblemHttpResult>> SetupAsync(
        ConfirmPasswordRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        CancellationToken ct)
    {
        var user = await db.CurrentUserAsync(principal, ct);
        if (!hasher.Matches(user, request.Password))
        {
            return WrongPassword();
        }
        if (user.TotpEnabled)
        {
            return AlreadyOn();
        }

        user.TotpSecret = Totp.NewSecret();
        user.TotpLastStep = 0;
        user.TotpFailures = 0;
        user.TotpLockedUntil = null;
        await db.SaveChangesAsync(ct);

        var secret = Totp.ToBase32(user.TotpSecret);
        return TypedResults.Ok(new TwoFactorSetupResponse(
            secret, $"otpauth://totp/{Issuer}:{Uri.EscapeDataString(user.Email)}?secret={secret}&issuer={Issuer}"));
    }

    private static async Task<Results<Ok<RecoveryCodesResponse>, ValidationProblem, ProblemHttpResult>> EnableAsync(
        EnableTwoFactorRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        TwoFactor twoFactor,
        AuditLog audit,
        CancellationToken ct)
    {
        var user = await db.CurrentUserAsync(principal, ct);
        if (user.TotpEnabled)
        {
            return AlreadyOn();
        }
        if (await twoFactor.VerifyAsync(user, request.Code, ct) != CodeResult.App)
        {
            return Problems.Invalid(nameof(request.Code), "That code is not correct. Enter the newest code from the app.");
        }

        user.TotpEnabled = true;
        var codes = twoFactor.AddRecoveryCodes(user);
        audit.Add(AuditActions.TwoFactorEnabled, user);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new RecoveryCodesResponse(codes));
    }

    private static async Task<Results<NoContent, ValidationProblem>> DisableAsync(
        DisableTwoFactorRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        TwoFactor twoFactor,
        AuditLog audit,
        CancellationToken ct)
    {
        var user = await db.CurrentUserAsync(principal, ct);
        if (!hasher.Matches(user, request.Password))
        {
            return WrongPassword();
        }

        if (user.TotpEnabled)
        {
            if (string.IsNullOrWhiteSpace(request.Code))
            {
                return Problems.Invalid(
                    nameof(request.Code), "Enter the code from your authenticator app, or a recovery code.");
            }
            var code = await twoFactor.VerifyAsync(user, request.Code, ct);
            if (code is CodeResult.Wrong or CodeResult.Locked)
            {
                return Problems.Invalid(nameof(request.Code), code is CodeResult.Locked
                    ? "Too many wrong codes. Wait 15 minutes and try again."
                    : "That code is not correct. Enter the newest code from the app.");
            }

            await twoFactor.RemoveAsync(user, ct);
            audit.Add(AuditActions.TwoFactorDisabled, user, code is CodeResult.Recovery ? "recovery code" : null);
            await db.SaveChangesAsync(ct);
        }
        return TypedResults.NoContent();
    }

    /// <summary>For someone who lost both their phone and their recovery codes.</summary>
    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> ResetAsync(
        Guid id, ClaimsPrincipal principal, AppDbContext db, TwoFactor twoFactor, AuditLog audit, CancellationToken ct)
    {
        if (id == principal.GetUserId())
        {
            return Problems.Conflict("Turn off your own two-factor sign-in from your profile.");
        }
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id, ct);
        if (user is null)
        {
            return TypedResults.NotFound();
        }
        if (!await db.CanManageAsync(principal, user, ct))
        {
            return Problems.ExceedsOwnPermissions();
        }

        if (user.TotpEnabled)
        {
            await twoFactor.RemoveAsync(user, ct);
            user.RevokeTokens();
            audit.Add(AuditActions.TwoFactorReset, user);
            await db.SaveChangesAsync(ct);
        }
        return TypedResults.NoContent();
    }

    private static bool Matches(this IPasswordHasher<User> hasher, User user, string password) =>
        hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;

    private static ValidationProblem WrongPassword() =>
        Problems.Invalid(nameof(ConfirmPasswordRequest.Password), "Current password is incorrect.");

    private static ProblemHttpResult AlreadyOn() => Problems.Conflict("Two-factor sign-in is already on.");
}
