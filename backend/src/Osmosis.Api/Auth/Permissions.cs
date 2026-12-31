namespace Osmosis.Api.Auth;

public static class Permissions
{
    public const string DashboardView = "dashboard.view";
    public const string UsersView = "users.view";
    public const string UsersManage = "users.manage";
    public const string RolesManage = "roles.manage";
    public const string DepartmentsManage = "departments.manage";
    public const string TasksManage = "tasks.manage";
    public const string ApprovalsManage = "approvals.manage";
    public const string AuditView = "audit.view";

    public static readonly IReadOnlyList<string> All =
        [DashboardView, UsersView, UsersManage, RolesManage, DepartmentsManage, TasksManage, ApprovalsManage, AuditView];

    /// <summary>Deduplicates, orders and adds implied permissions: managing users requires viewing them.</summary>
    public static List<string> Normalize(IEnumerable<string> permissions)
    {
        var granted = permissions.ToHashSet();
        if (granted.Contains(UsersManage))
        {
            granted.Add(UsersView);
        }
        return [.. All.Where(granted.Contains)];
    }
}
