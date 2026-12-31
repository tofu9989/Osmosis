using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Osmosis.Api.Audit;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;
using Osmosis.Api.Email;

namespace Osmosis.Api.Endpoints;

public static class AuthEndpoints
{
    public const string LoginRateLimit = "login";

    private static readonly User UnknownUser = new() { Email = "", Name = "" };
    private static readonly string UnknownUserHash =
        new PasswordHasher<User>().HashPassword(UnknownUser, Guid.NewGuid().ToString());

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth");
        group.MapPost("/login", LoginAsync).RequireRateLimiting(LoginRateLimit);
        group.MapPost("/forgot-password", ForgotPassword).RequireRateLimiting(LoginRateLimit);
        group.MapPost("/reset-password", ResetPasswordAsync).RequireRateLimiting(LoginRateLimit);
        group.MapGet("/me", MeAsync).RequireAuthorization();
        group.MapPut("/me", UpdateMeAsync).RequireAuthorization();
        group.MapPost("/change-password", ChangePasswordAsync)
            .RequireAuthorization()
            .RequireRateLimiting(LoginRateLimit);
    }

    private static async Task<Results<Ok<LoginResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        TokenService tokens,
        AuditLog audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        var email = User.NormalizeEmail(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);

        // Always hash, so response time does not reveal whether the account exists or is still waiting on its invite.
        var hash = user is { PasswordHash.Length: > 0 } ? user.PasswordHash : UnknownUserHash;
        var result = hasher.VerifyHashedPassword(user ?? UnknownUser, hash, request.Password);

        if (user is not { IsActive: true } || result == PasswordVerificationResult.Failed)
        {
            audit.Add(AuditActions.LoginFailed, user?.Id, email);
            await db.SaveChangesAsync(ct);
            return TypedResults.Problem(
                title: "Invalid email or password.", statusCode: StatusCodes.Status401Unauthorized);
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = hasher.HashPassword(user, request.Password);
        }

        user.LastLoginAt = clock.GetUtcNow().UtcDateTime;
        audit.Add(AuditActions.Login, user, actor: user);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(SignIn(user, tokens));
    }

    private static Accepted ForgotPassword(ForgotPasswordRequest request, AccountLinks links)
    {
        links.RequestReset(User.NormalizeEmail(request.Email));
        return TypedResults.Accepted((string?)null);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> ResetPasswordAsync(
        ResetPasswordRequest request,
        AppDbContext db,
        AccountLinks links,
        IPasswordHasher<User> hasher,
        AuditLog audit,
        CancellationToken ct)
    {
        var token = await links.FindAsync(request.Token, ct);
        if (token is null)
        {
            return InvalidLink();
        }

        token.User.PasswordHash = hasher.HashPassword(token.User, request.NewPassword);
        token.User.RevokeTokens();
        db.AccountTokens.Remove(token);
        audit.Add(AuditActions.PasswordReset, token.User, actor: token.User);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request used the same link first.
            return InvalidLink();
        }
        return TypedResults.NoContent();
    }

    private static ProblemHttpResult InvalidLink() => TypedResults.Problem(
        title: "This link is invalid or has expired.", statusCode: StatusCodes.Status400BadRequest);

    private static async Task<Ok<UserResponse>> MeAsync(
        ClaimsPrincipal principal, AppDbContext db, CancellationToken ct) =>
        TypedResults.Ok(UserResponse.From(await CurrentUserAsync(principal, db, ct)));

    private static async Task<Ok<UserResponse>> UpdateMeAsync(
        UpdateProfileRequest request, ClaimsPrincipal principal, AppDbContext db, AuditLog audit, CancellationToken ct)
    {
        var user = await CurrentUserAsync(principal, db, ct);
        var name = request.Name.Trim();
        if (AuditLog.Describe(("name", user.Name, name)) is { } changes)
        {
            user.Name = name;
            audit.Add(AuditActions.ProfileUpdated, user, changes);
            await db.SaveChangesAsync(ct);
        }
        return TypedResults.Ok(UserResponse.From(user));
    }

    /// <summary>Ends every other session and returns a fresh token for this one.</summary>
    private static async Task<Results<Ok<LoginResponse>, ValidationProblem>> ChangePasswordAsync(
        ChangePasswordRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        TokenService tokens,
        AccountLinks links,
        AuditLog audit,
        CancellationToken ct)
    {
        var user = await CurrentUserAsync(principal, db, ct);
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword)
            == PasswordVerificationResult.Failed)
        {
            return Problems.Invalid(nameof(request.CurrentPassword), "Current password is incorrect.");
        }

        await links.RevokeAsync(user.Id, ct);
        user.PasswordHash = hasher.HashPassword(user, request.NewPassword);
        user.RevokeTokens();
        audit.Add(AuditActions.PasswordChanged, user);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(SignIn(user, tokens));
    }

    private static Task<User> CurrentUserAsync(ClaimsPrincipal principal, AppDbContext db, CancellationToken ct)
    {
        var id = principal.GetUserId();
        return db.Users.SingleAsync(u => u.Id == id, ct);
    }

    private static LoginResponse SignIn(User user, TokenService tokens)
    {
        var token = tokens.Create(user);
        return new LoginResponse(token.Value, token.ExpiresAt, UserResponse.From(user));
    }
}
