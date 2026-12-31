namespace Osmosis.Api.Data;

public class User
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Email { get; set; }
    public required string Name { get; set; }
    public string PasswordHash { get; set; } = "";
    public Guid RoleId { get; set; }
    public Role Role { get; set; } = null!;
    public Guid? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>Embedded in issued tokens; rotating it revokes every token the user holds.</summary>
    public string SecurityStamp { get; set; } = NewStamp();

    /// <summary>Shared with the user's authenticator app. Not in use until <see cref="TotpEnabled"/> is set.</summary>
    public byte[]? TotpSecret { get; set; }
    public bool TotpEnabled { get; set; }

    /// <summary>The last code accepted, so the same one cannot be used twice.</summary>
    public long TotpLastStep { get; set; }
    public int TotpFailures { get; set; }
    public DateTime? TotpLockedUntil { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }

    public void RevokeTokens() => SecurityStamp = NewStamp();

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static string NewStamp() => Guid.NewGuid().ToString("N");
}
