using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Osmosis.Api.Data;

namespace Osmosis.Api.Auth;

public static class AuthSetup
{
    /// <summary>Role names are needed both to manage roles and to filter or edit users.</summary>
    public const string RolesReadPolicy = "roles.read";

    /// <summary>Names and emails of active users, for forms that choose a person.</summary>
    public const string PeopleReadPolicy = "people.read";

    public static IServiceCollection AddJwtAuth(this IServiceCollection services)
    {
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<TokenService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKey = jwt.Value.CreateSigningKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = AppClaims.Name,
                };
                bearer.Events = new JwtBearerEvents { OnTokenValidated = LoadCurrentAccessAsync };
            });

        var authorization = services.AddAuthorizationBuilder();
        foreach (var permission in Permissions.All)
        {
            authorization.AddPolicy(permission, policy => policy.RequireClaim(AppClaims.Permission, permission));
        }
        authorization.AddPolicy(RolesReadPolicy, policy =>
            policy.RequireClaim(AppClaims.Permission, Permissions.UsersView, Permissions.RolesManage));
        authorization.AddPolicy(PeopleReadPolicy, policy =>
            policy.RequireClaim(
                AppClaims.Permission, Permissions.UsersView, Permissions.DepartmentsManage, Permissions.TasksManage));
        return services;
    }

    public static Guid GetUserId(this ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    /// <summary>
    /// Guards against privilege escalation: nobody may grant, or act on someone holding, permissions they lack.
    /// </summary>
    public static bool HoldsAll(this ClaimsPrincipal principal, IEnumerable<string> permissions) =>
        permissions.All(p => principal.HasClaim(AppClaims.Permission, p));

    // Permissions come from the database rather than the token, so revoking access takes effect immediately.
    private static async Task LoadCurrentAccessAsync(TokenValidatedContext context)
    {
        var principal = context.Principal!;
        var stamp = principal.FindFirstValue(AppClaims.Stamp);
        if (Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id))
        {
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(
                u => u.Id == id && u.IsActive && u.SecurityStamp == stamp,
                context.HttpContext.RequestAborted);
            if (user is not null)
            {
                principal.AddIdentity(new ClaimsIdentity(
                [
                    new Claim(AppClaims.Email, user.Email),
                    .. user.Role.EffectivePermissions.Select(p => new Claim(AppClaims.Permission, p)),
                ]));
                return;
            }
        }

        context.Fail("The token has been revoked.");
    }
}
