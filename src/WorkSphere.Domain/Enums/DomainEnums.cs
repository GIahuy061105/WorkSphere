namespace WorkSphere.Domain.Enums;

public enum EmploymentStatus
{
    Active = 1,
    OnLeave = 2,
    Probation = 3,
    Terminated = 4
}

public enum ProjectStatus
{
    Planning = 1,
    Active = 2,
    OnHold = 3,
    Completed = 4,
    Cancelled = 5
}

public enum ProjectPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public enum ProjectMemberRole
{
    ProjectManager = 1,
    TeamLeader = 2,
    Member = 3,
    Viewer = 4
}

public enum WorkTaskStatus
{
    ToDo = 1,
    InProgress = 2,
    InReview = 3,
    Done = 4
}

public enum TaskPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Urgent = 4
}

public enum TaskDependencyType
{
    FinishToStart = 1,
    StartToStart = 2,
    FinishToFinish = 3
}

public enum NotificationType
{
    TaskAssigned = 1,
    DeadlineChanged = 2,
    TaskCommented = 3,
    TaskDueSoon = 4,
    TaskOverdue = 5,
    ProjectMemberAdded = 6,
    System = 7
}

public enum NotificationDeliveryStatus
{
    Pending = 1,
    Sent = 2,
    Failed = 3
}

public enum AuditAction
{
    Login = 1,
    LoginFailed = 2,
    Logout = 3,
    Create = 4,
    Update = 5,
    Delete = 6,
    RoleAssigned = 7,
    PermissionChanged = 8,
    PasswordChanged = 9,
    TokenRevoked = 10
}
