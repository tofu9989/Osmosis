using System.ComponentModel.DataAnnotations;
using Osmosis.Api.Data;

namespace Osmosis.Api.Endpoints;

public record LoginRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128)] string Password);

public record LoginResponse(string AccessToken, DateTime ExpiresAt, UserResponse User);

public record CreateUserRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(100)] string Name,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    UserRole Role,
    bool IsActive = true);

/// <param name="Password">Leave null to keep the current password.</param>
public record UpdateUserRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(100)] string Name,
    UserRole Role,
    bool IsActive,
    [StringLength(128, MinimumLength = 8)] string? Password = null);

public record UserResponse(
    Guid Id,
    string Email,
    string Name,
    UserRole Role,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? LastLoginAt)
{
    public static UserResponse From(User user) => new(
        user.Id, user.Email, user.Name, user.Role, user.IsActive, user.CreatedAt, user.LastLoginAt);
}

public record PagedResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public record DashboardResponse(
    int TotalUsers,
    int ActiveUsers,
    int AdminUsers,
    int NewUsersLast30Days,
    IReadOnlyList<UserResponse> RecentUsers);
