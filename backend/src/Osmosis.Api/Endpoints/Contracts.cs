using System.ComponentModel.DataAnnotations;
using Osmosis.Api.Data;

namespace Osmosis.Api.Endpoints;

/// <param name="Code">From the authenticator app, or a recovery code. Needed only when two-factor is on.</param>
public record LoginRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128)] string Password,
    [StringLength(30)] string? Code = null);

public record ConfirmPasswordRequest([Required, StringLength(128)] string Password);

/// <param name="Code">From the authenticator app, or a recovery code. Needed only when two-factor is on.</param>
public record DisableTwoFactorRequest(
    [Required, StringLength(128)] string Password,
    [StringLength(30)] string? Code = null);

public record EnableTwoFactorRequest([Required, StringLength(30)] string Code);

/// <param name="Uri">For the QR code that authenticator apps scan.</param>
public record TwoFactorSetupResponse(string Secret, string Uri);

public record RecoveryCodesResponse(IReadOnlyList<string> Codes);

public record LoginResponse(string AccessToken, DateTime ExpiresAt, UserResponse User);

public record ForgotPasswordRequest([Required, EmailAddress, StringLength(254)] string Email);

public record ResetPasswordRequest(
    [Required, StringLength(100)] string Token,
    [Required, StringLength(128, MinimumLength = 8)] string NewPassword);

public record UpdateProfileRequest([Required, StringLength(100)] string Name);

public record ChangePasswordRequest(
    [Required, StringLength(128)] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 8)] string NewPassword);

/// <param name="Password">Leave null to email the user an invite to choose their own.</param>
public record CreateUserRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(100)] string Name,
    Guid RoleId,
    [StringLength(128, MinimumLength = 8)] string? Password = null,
    bool IsActive = true,
    Guid? DepartmentId = null);

/// <param name="Password">Leave null to keep the current password.</param>
public record UpdateUserRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(100)] string Name,
    Guid RoleId,
    bool IsActive,
    [StringLength(128, MinimumLength = 8)] string? Password = null,
    Guid? DepartmentId = null);

public record ImportResponse(int Imported);

public record ImportError(long Line, string Message);

public record UserRoleResponse(Guid Id, string Name, IReadOnlyList<string> Permissions);

public record UserDepartmentResponse(Guid Id, string Name);

public record UserResponse(
    Guid Id,
    string Email,
    string Name,
    UserRoleResponse Role,
    UserDepartmentResponse? Department,
    bool IsActive,
    bool HasPassword,
    bool TwoFactorEnabled,
    DateTime CreatedAt,
    DateTime? LastLoginAt)
{
    public static UserResponse From(User user) => new(
        user.Id,
        user.Email,
        user.Name,
        new UserRoleResponse(user.Role.Id, user.Role.Name, user.Role.EffectivePermissions),
        user.Department is null ? null : new UserDepartmentResponse(user.Department.Id, user.Department.Name),
        user.IsActive,
        user.PasswordHash.Length > 0,
        user.TotpEnabled,
        user.CreatedAt,
        user.LastLoginAt);
}

public record RoleRequest(
    [Required, StringLength(50)] string Name,
    [Required] IReadOnlyList<string> Permissions);

public record RoleResponse(
    Guid Id, string Name, bool IsSystem, IReadOnlyList<string> Permissions, int UserCount)
{
    public static RoleResponse From(Role role, int userCount) =>
        new(role.Id, role.Name, role.IsSystem, role.EffectivePermissions, userCount);
}

public record DepartmentRequest([Required, StringLength(100)] string Name, Guid? HeadId = null);

public record DepartmentResponse(Guid Id, string Name, Guid? HeadId, string? HeadName, int MemberCount);

public record PersonResponse(Guid Id, string Name, string Email);

public record TaskRequest(
    [Required, StringLength(200)] string Title,
    Guid AssigneeId,
    [StringLength(2000)] string? Description = null,
    DateOnly? DueDate = null);

public record TaskStatusRequest(TaskItemStatus Status);

public record TaskResponse(
    Guid Id,
    string Title,
    string? Description,
    TaskItemStatus Status,
    DateOnly? DueDate,
    bool IsOverdue,
    Guid? AssigneeId,
    string? AssigneeName,
    string? CreatorName,
    bool CanEdit);

public record ApprovalCreateRequest(
    ApprovalType Type,
    [Required, StringLength(1000)] string Reason,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    decimal? Amount = null);

public record DecisionRequest(bool Approve, [StringLength(1000)] string? Note = null);

public record ApprovalResponse(
    Guid Id,
    ApprovalType Type,
    ApprovalStatus Status,
    string RequesterName,
    DateOnly? StartDate,
    DateOnly? EndDate,
    decimal? Amount,
    string Reason,
    DateTime CreatedAt,
    string? DeciderName,
    DateTime? DecidedAt,
    string? DecisionNote);

/// <param name="CanReview">Whether the caller decides requests at all, as a department head or by permission.</param>
public record ApprovalSummaryResponse(bool CanReview, int Pending);

public record ProductRequest(
    [Required, StringLength(50)] string Sku,
    [Required, StringLength(200)] string Name,
    [Required, StringLength(20)] string Unit,
    [Range(0, InventoryEndpoints.MaxQuantity)] int MinimumQuantity = 0);

public record ProductResponse(Guid Id, string Sku, string Name, string Unit, int Quantity, int MinimumQuantity, bool IsLow);

/// <param name="Change">Positive to receive stock, negative to issue it.</param>
public record StockMovementRequest(
    [Range(-InventoryEndpoints.MaxQuantity, InventoryEndpoints.MaxQuantity)] int Change,
    [StringLength(500)] string? Note = null);

/// <param name="UserEmail">Null on movements recorded before emails were stored.</param>
public record StockMovementResponse(
    Guid Id, int Change, int BalanceAfter, string? Note, DateTime At, string UserName, string? UserEmail);

public record PagedResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public record DashboardResponse(
    int TotalUsers,
    int ActiveUsers,
    int AdminUsers,
    int NewUsersLast30Days,
    IReadOnlyList<RecentUserResponse> RecentUsers,
    IReadOnlyList<DailyActivity> Daily);

/// <summary>Deliberately small: seeing the dashboard does not require permission to view users.</summary>
public record RecentUserResponse(Guid Id, string Name, string Email, DateTime CreatedAt);

public record DailyActivity(DateOnly Date, int NewUsers, int SignIns);
