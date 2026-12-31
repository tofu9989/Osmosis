using Osmosis.Api.Auth;

namespace Osmosis.Api.Data;

public class Role
{
    public static readonly Guid AdminId = new("00000000-0000-0000-0000-000000000001");
    public static readonly Guid UserId = new("00000000-0000-0000-0000-000000000002");

    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Name { get; set; }

    /// <summary>The built-in administrator role: always holds every permission and cannot be changed.</summary>
    public bool IsSystem { get; set; }

    public List<string> Permissions { get; set; } = [];

    public IReadOnlyList<string> EffectivePermissions => IsSystem ? Auth.Permissions.All : Permissions;
}
