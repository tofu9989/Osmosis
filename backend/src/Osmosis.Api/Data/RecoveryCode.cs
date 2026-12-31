namespace Osmosis.Api.Data;

/// <summary>A single-use code for signing in without the authenticator app. Only its hash is stored.</summary>
public class RecoveryCode
{
    public Guid UserId { get; set; }
    public required string CodeHash { get; set; }
}
