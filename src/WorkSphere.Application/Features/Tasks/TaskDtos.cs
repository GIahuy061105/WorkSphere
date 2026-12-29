using WorkSphere.Application.Common.Models;
using WorkSphere.Domain.Enums;

namespace WorkSphere.Application.Features.Tasks;

public class TaskQueryParameters : QueryParameters
{
    public Guid? ProjectId { get; set; }
    public Guid? AssigneeId { get; set; }
    public WorkTaskStatus? Status { get; set; }
    public TaskPriority? Priority { get; set; }
    public bool? OverdueOnly { get; set; }
}

public record TaskAssigneeDto(Guid UserId, string FullName, string Email, DateTime AssignedAt);
public record SubtaskDto(Guid Id, string Title, bool IsCompleted, int SortOrder);
public record TaskCommentDto(Guid Id, Guid AuthorId, string AuthorName, string Content, DateTime CreatedAt);
public record TaskHistoryDto(Guid Id, Guid ChangedById, string ChangedByName, string FieldName, string? OldValue, string? NewValue, DateTime ChangedAt);

public record TaskDto(
    Guid Id,
    Guid ProjectId,
    string ProjectName,
    string Title,
    string? Description,
    WorkTaskStatus Status,
    TaskPriority Priority,
    decimal EstimatedHours,
    decimal ActualHours,
    DateTime? DueDate,
    DateTime? CompletedAt,
    string RowVersion,
    IReadOnlyList<TaskAssigneeDto> Assignees,
    IReadOnlyList<SubtaskDto> Subtasks,
    DateTime CreatedAt);

public record CreateTaskRequest(
    Guid ProjectId,
    string Title,
    string? Description,
    TaskPriority Priority = TaskPriority.Medium,
    decimal EstimatedHours = 0,
    DateTime? DueDate = null,
    List<Guid>? AssigneeUserIds = null,
    List<string>? SubtaskTitles = null);

public record UpdateTaskRequest(
    string Title,
    string? Description,
    TaskPriority Priority,
    decimal EstimatedHours,
    DateTime? DueDate,
    string RowVersion);

public record ChangeTaskStatusRequest(WorkTaskStatus Status);
public record AssignTaskRequest(List<Guid> UserIds);
public record AddTaskCommentRequest(string Content);
public record AddSubtaskRequest(string Title, int SortOrder = 0);
public record AddTaskDependencyRequest(Guid DependsOnTaskId, TaskDependencyType DependencyType = TaskDependencyType.FinishToStart);
public record LogTimeEntryRequest(decimal Hours, DateTime WorkDate, string? Description = null);
