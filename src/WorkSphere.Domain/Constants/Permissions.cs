namespace WorkSphere.Domain.Constants;

public static class Permissions
{
    public const string UsersView = "users.view";
    public const string UsersCreate = "users.create";
    public const string UsersUpdate = "users.update";
    public const string UsersDelete = "users.delete";

    public const string RolesView = "roles.view";
    public const string RolesManage = "roles.manage";

    public const string EmployeesView = "employees.view";
    public const string EmployeesCreate = "employees.create";
    public const string EmployeesUpdate = "employees.update";
    public const string EmployeesDelete = "employees.delete";

    public const string ProjectsView = "projects.view";
    public const string ProjectsCreate = "projects.create";
    public const string ProjectsUpdate = "projects.update";
    public const string ProjectsManageMembers = "projects.manage_members";

    public const string TasksView = "tasks.view";
    public const string TasksCreate = "tasks.create";
    public const string TasksUpdate = "tasks.update";
    public const string TasksAssign = "tasks.assign";
    public const string TasksComplete = "tasks.complete";

    public const string ReportsView = "reports.view";
    public const string ReportsExport = "reports.export";

    public const string AuditLogsView = "audit_logs.view";
    public const string SystemSettingsManage = "system_settings.manage";

    public static readonly IReadOnlyList<(string Code, string Name, string Module)> All = new[]
    {
        (UsersView, "View Users", "Identity"),
        (UsersCreate, "Create Users", "Identity"),
        (UsersUpdate, "Update Users", "Identity"),
        (UsersDelete, "Delete Users", "Identity"),
        (RolesView, "View Roles", "Authorization"),
        (RolesManage, "Manage Roles & Permissions", "Authorization"),
        (EmployeesView, "View Employees", "Organization"),
        (EmployeesCreate, "Create Employees", "Organization"),
        (EmployeesUpdate, "Update Employees", "Organization"),
        (EmployeesDelete, "Delete Employees", "Organization"),
        (ProjectsView, "View Projects", "Project"),
        (ProjectsCreate, "Create Projects", "Project"),
        (ProjectsUpdate, "Update Projects", "Project"),
        (ProjectsManageMembers, "Manage Project Members", "Project"),
        (TasksView, "View Tasks", "Task"),
        (TasksCreate, "Create Tasks", "Task"),
        (TasksUpdate, "Update Tasks", "Task"),
        (TasksAssign, "Assign Tasks", "Task"),
        (TasksComplete, "Complete Tasks", "Task"),
        (ReportsView, "View Reports", "Reporting"),
        (ReportsExport, "Export Reports", "Reporting"),
        (AuditLogsView, "View Audit Logs", "Administration"),
        (SystemSettingsManage, "Manage System Settings", "Administration")
    };
}

public static class SystemRoles
{
    public const string SuperAdmin = "Super Admin";
    public const string Admin = "Admin";
    public const string ProjectManager = "Project Manager";
    public const string TeamLeader = "Team Leader";
    public const string Employee = "Employee";
}
