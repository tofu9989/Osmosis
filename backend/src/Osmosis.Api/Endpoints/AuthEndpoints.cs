using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Osmosis.Api.Audit;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;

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

        // Always hash, so response time does not reveal whether the account exists.
        var result = hasher.VerifyHashedPassword(
            user ?? UnknownUser, user?.PasswordHash ?? UnknownUserHash, request.Password);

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
        AuditLog audit,
        CancellationToken ct)
    {
        var user = await CurrentUserAsync(principal, db, ct);
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword)
            == PasswordVerificationResult.Failed)
        {
            return Problems.Invalid(nameof(request.CurrentPassword), "Current password is incorrect.");
        }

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
