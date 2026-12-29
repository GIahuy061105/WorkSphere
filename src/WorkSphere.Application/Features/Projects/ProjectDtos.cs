using WorkSphere.Application.Common.Models;
using WorkSphere.Domain.Enums;

namespace WorkSphere.Application.Features.Projects;

public class ProjectQueryParameters : QueryParameters
{
    public ProjectStatus? Status { get; set; }
    public ProjectPriority? Priority { get; set; }
}

public record ProjectMemberDto(Guid UserId, string FullName, string Email, ProjectMemberRole Role, DateTime JoinedAt);

public record ProjectDto(
    Guid Id,
    string Name,
    string Code,
    string? Description,
    DateTime StartDate,
    DateTime? EndDate,
    decimal Budget,
    ProjectPriority Priority,
    ProjectStatus Status,
    string RowVersion,
    int MemberCount,
    int TaskCount,
    DateTime CreatedAt);

public record ProjectOverviewDto(
    Guid Id,
    string Name,
    string Code,
    ProjectStatus Status,
    ProjectPriority Priority,
    DateTime StartDate,
    DateTime? EndDate,
    decimal Budget,
    int TotalTasks,
    int CompletedTasks,
    int InProgressTasks,
    int OverdueTasks,
    double CompletionPercentage,
    decimal TotalEstimatedHours,
    decimal TotalActualHours,
    IReadOnlyList<ProjectMemberDto> Members);

public record CreateProjectRequest(
    string Name,
    string Code,
    string? Description,
    DateTime StartDate,
    DateTime? EndDate,
    decimal Budget,
    ProjectPriority Priority = ProjectPriority.Medium,
    ProjectStatus Status = ProjectStatus.Planning,
    Guid? ProjectManagerUserId = null,
    List<Guid>? MemberUserIds = null,
    bool CreateDefaultTask = true);

public record UpdateProjectRequest(
    string Name,
    string? Description,
    DateTime StartDate,
    DateTime? EndDate,
    decimal Budget,
    ProjectPriority Priority,
    ProjectStatus Status,
    string? RowVersion = null);

public record AddProjectMemberRequest(Guid UserId, ProjectMemberRole Role = ProjectMemberRole.Member);
