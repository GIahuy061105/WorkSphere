using WorkSphere.Domain.Common;
using WorkSphere.Domain.Enums;

namespace WorkSphere.Domain.Entities;

public class WorkTask : SoftDeletableEntity, IHasRowVersion
{
    public Guid ProjectId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public WorkTaskStatus Status { get; set; } = WorkTaskStatus.ToDo;
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public decimal EstimatedHours { get; set; }
    public decimal ActualHours { get; set; }
    public DateTime? DueDate { get; set; }
    public DateTime? CompletedAt { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Project Project { get; set; } = null!;
    public ICollection<TaskAssignee> Assignees { get; set; } = new List<TaskAssignee>();
    public ICollection<Subtask> Subtasks { get; set; } = new List<Subtask>();
    public ICollection<TaskDependency> Dependencies { get; set; } = new List<TaskDependency>();
    public ICollection<TaskDependency> DependentTasks { get; set; } = new List<TaskDependency>();
    public ICollection<TaskComment> Comments { get; set; } = new List<TaskComment>();
    public ICollection<TaskAttachment> Attachments { get; set; } = new List<TaskAttachment>();
    public ICollection<TaskHistory> Histories { get; set; } = new List<TaskHistory>();
    public ICollection<TimeEntry> TimeEntries { get; set; } = new List<TimeEntry>();
}

public class TaskAssignee
{
    public Guid TaskId { get; set; }
    public Guid UserId { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    public string? AssignedBy { get; set; }

    public WorkTask Task { get; set; } = null!;
    public User User { get; set; } = null!;
}

public class Subtask : AuditableEntity
{
    public Guid TaskId { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public int SortOrder { get; set; }

    public WorkTask Task { get; set; } = null!;
}

public class TaskDependency : BaseEntity
{
    public Guid TaskId { get; set; }
    public Guid DependsOnTaskId { get; set; }
    public TaskDependencyType DependencyType { get; set; } = TaskDependencyType.FinishToStart;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public WorkTask Task { get; set; } = null!;
    public WorkTask DependsOnTask { get; set; } = null!;
}

public class TaskComment : SoftDeletableEntity
{
    public Guid TaskId { get; set; }
    public Guid AuthorId { get; set; }
    public string Content { get; set; } = string.Empty;

    public WorkTask Task { get; set; } = null!;
    public User Author { get; set; } = null!;
}

public class TaskAttachment : BaseEntity
{
    public Guid TaskId { get; set; }
    public Guid UploadedById { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string FileUrl { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public WorkTask Task { get; set; } = null!;
    public User UploadedBy { get; set; } = null!;
}

public class TaskHistory : BaseEntity
{
    public Guid TaskId { get; set; }
    public Guid ChangedById { get; set; }
    public string FieldName { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    public WorkTask Task { get; set; } = null!;
    public User ChangedBy { get; set; } = null!;
}
