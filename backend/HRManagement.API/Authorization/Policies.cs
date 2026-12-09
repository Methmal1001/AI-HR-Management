namespace HRManagement.API.Authorization;

/// <summary>Role names stored in the Roles table.</summary>
public static class RoleNames
{
    public const string SystemAdministrator = "System Administrator";
    public const string HrManager = "HR Manager";
    public const string HrOfficer = "HR Officer";
    public const string HrPortalOperatingOfficer = "HR Portal Operating Officer";
    public const string Employee = "Employee";
}

/// <summary>
/// Authorization policies. Every endpoint requires a signed-in user (fallback policy in Program.cs);
/// these narrow it further. Endpoints with no policy (holidays, HR policies, AI assistant, auth/me)
/// are open to every signed-in user.
/// </summary>
public static class Policies
{
    /// <summary>Company-wide HR data: employees, attendance, leave, payroll, reports, ...</summary>
    public const string HrStaff = nameof(HrStaff);

    /// <summary>User accounts, roles, audit trail, system settings.</summary>
    public const string SystemAdmin = nameof(SystemAdmin);

    public static readonly string[] HrStaffRoles =
    [
        RoleNames.SystemAdministrator, RoleNames.HrManager, RoleNames.HrOfficer, RoleNames.HrPortalOperatingOfficer,
    ];
}
