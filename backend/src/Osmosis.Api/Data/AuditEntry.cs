namespace Osmosis.Api.Data;

/// <summary>
/// Names are copied rather than referenced, so history survives renames and deletions.
/// </summary>
public class AuditEntry
{
    public long Id { get; set; }
    public DateTime At { get; set; }
    public required string Action { get; set; }

    /// <summary>Null when nobody was signed in, such as a failed login.</summary>
    public Guid? ActorId { get; set; }
    public string? ActorEmail { get; set; }

    public Guid? TargetId { get; set; }
    public required string Target { get; set; }
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
}
