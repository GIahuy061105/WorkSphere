using WorkSphere.Domain.Enums;

namespace WorkSphere.Application.Features.Reports;

public record DashboardSummaryDto(
    int ActiveProjectsCount,
    int TotalTasksCount,
    int OverdueTasksCount,
    double TaskCompletionRate,
    IReadOnlyList<TaskStatusCountDto> TasksByStatus);

public record TaskStatusCountDto(WorkTaskStatus Status, int Count);

public record ProjectReportDto(
    Guid ProjectId,
    string ProjectCode,
    string ProjectName,
    ProjectStatus Status,
    int TotalTasks,
    int CompletedTasks,
    int OverdueTasks,
    double CompletionRate,
    decimal EstimatedHours,
    decimal ActualHours);

public record EmployeeReportDto(
    Guid EmployeeId,
    string EmployeeCode,
    string FullName,
    string DepartmentName,
    int AssignedTasksCount,
    int CompletedTasksCount,
    decimal LoggedHours);

public record OverdueTaskReportDto(
    Guid TaskId,
    string Title,
    Guid ProjectId,
    string ProjectName,
    TaskPriority Priority,
    WorkTaskStatus Status,
    DateTime DueDate,
    int DaysOverdue);
