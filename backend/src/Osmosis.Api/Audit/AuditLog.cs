using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;

namespace Osmosis.Api.Audit;

public static class AuditActions
{
    public const string Login = "auth.login";
    public const string LoginFailed = "auth.login_failed";
    public const string ProfileUpdated = "profile.updated";
    public const string PasswordChanged = "profile.password_changed";
    public const string PasswordReset = "auth.password_reset";
    public const string TwoFactorEnabled = "two_factor.enabled";
    public const string TwoFactorDisabled = "two_factor.disabled";
    public const string TwoFactorReset = "two_factor.reset";
    public const string UserInvited = "user.invited";
    public const string UserCreated = "user.created";
    public const string UserUpdated = "user.updated";
    public const string UserDeleted = "user.deleted";
    public const string RoleCreated = "role.created";
    public const string RoleUpdated = "role.updated";
    public const string RoleDeleted = "role.deleted";
    public const string TaskCreated = "task.created";
    public const string TaskUpdated = "task.updated";
    public const string TaskDeleted = "task.deleted";
    public const string ApprovalRequested = "approval.requested";
    public const string ApprovalApproved = "approval.approved";
    public const string ApprovalRejected = "approval.rejected";
    public const string ApprovalCancelled = "approval.cancelled";
    public const string ProductCreated = "product.created";
    public const string ProductUpdated = "product.updated";
    public const string ProductDeleted = "product.deleted";
    public const string StockMoved = "stock.moved";
    public const string DepartmentCreated = "department.created";
    public const string DepartmentUpdated = "department.updated";
    public const string DepartmentDeleted = "department.deleted";
}

/// <summary>
/// Entries join the caller's unit of work, so a change and its audit record are saved together or not at all.
/// </summary>
public class AuditLog(AppDbContext db, IHttpContextAccessor http, TimeProvider clock)
{
    public void Add(string action, User target, string? details = null, User? actor = null) =>
        Add(action, target.Id, target.Email, details, actor);

    public void Add(string action, Role target, string? details = null) =>
        Add(action, target.Id, target.Name, details);

    public void Add(string action, Guid? targetId, string target, string? details = null, User? actor = null)
    {
        var context = http.HttpContext;
        var principal = context?.User;
        db.AuditEntries.Add(new AuditEntry
        {
            At = clock.GetUtcNow().UtcDateTime,
            Action = action,
            ActorId = actor?.Id
                ?? (Guid.TryParse(principal?.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) ? id : null),
            ActorEmail = actor?.Email ?? principal?.FindFirstValue(AppClaims.Email),
            TargetId = targetId,
            Target = target,
            Details = details,
            IpAddress = context?.Connection.RemoteIpAddress?.ToString(),
        });
    }

    /// <summary>Describes the fields that differ, or returns null when nothing changed.</summary>
    public static string? Describe(params ReadOnlySpan<(string Field, string From, string To)> fields)
    {
        var changes = new List<string>();
        foreach (var (field, from, to) in fields)
        {
            if (from != to)
            {
                changes.Add($"{field}: {from} → {to}");
            }
        }
        return changes.Count == 0 ? null : string.Join("; ", changes);
    }
}
