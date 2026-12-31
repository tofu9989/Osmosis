namespace Osmosis.Api.Data;

public enum UserRole
{
    User = 0,
    Admin = 1,
}

public class User
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Email { get; set; }
    public required string Name { get; set; }
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>Embedded in issued tokens; rotating it revokes every token the user holds.</summary>
    public string SecurityStamp { get; set; } = NewStamp();

    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }

    public void RevokeTokens() => SecurityStamp = NewStamp();

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static string NewStamp() => Guid.NewGuid().ToString("N");
}
