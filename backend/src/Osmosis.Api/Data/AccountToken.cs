namespace Osmosis.Api.Data;

/// <summary>A user's single outstanding invite or password-reset link; issuing another replaces it.</summary>
public class AccountToken
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    /// <summary>Only the hash is stored, so a leaked database does not contain usable links.</summary>
    public required string TokenHash { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
}
