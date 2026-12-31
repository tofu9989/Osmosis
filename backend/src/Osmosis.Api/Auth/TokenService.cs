using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Osmosis.Api.Data;

namespace Osmosis.Api.Auth;

public static class AppClaims
{
    public const string Name = "name";
    public const string Role = "role";
    public const string Stamp = "stamp";
}

public record AccessToken(string Value, DateTime ExpiresAt);

public class TokenService(IOptions<JwtOptions> options, TimeProvider clock)
{
    public AccessToken Create(User user)
    {
        var jwt = options.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(jwt.ExpiresMinutes);

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(AppClaims.Name, user.Name),
                new Claim(AppClaims.Role, user.Role.ToString()),
                new Claim(AppClaims.Stamp, user.SecurityStamp),
            ]),
            SigningCredentials = new SigningCredentials(jwt.CreateSigningKey(), SecurityAlgorithms.HmacSha256),
        });

        return new AccessToken(token, expires);
    }
}
