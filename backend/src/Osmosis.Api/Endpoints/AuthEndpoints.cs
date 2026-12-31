using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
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
    }

    private static async Task<Results<Ok<LoginResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        TokenService tokens,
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
            return TypedResults.Problem(
                title: "Invalid email or password.", statusCode: StatusCodes.Status401Unauthorized);
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = hasher.HashPassword(user, request.Password);
        }

        user.LastLoginAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);

        var token = tokens.Create(user);
        return TypedResults.Ok(new LoginResponse(token.Value, token.ExpiresAt, UserResponse.From(user)));
    }

    private static async Task<Results<Ok<UserResponse>, NotFound>> MeAsync(
        ClaimsPrincipal principal, AppDbContext db, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([principal.GetUserId()], ct);
        return user is null ? TypedResults.NotFound() : TypedResults.Ok(UserResponse.From(user));
    }
}
