using Microsoft.EntityFrameworkCore;
using WorkSphere.Application.Common.Exceptions;
using WorkSphere.Application.Common.Interfaces;
using WorkSphere.Application.Common.Models;
using WorkSphere.Domain.Constants;
using WorkSphere.Domain.Entities;
using WorkSphere.Domain.Enums;

namespace WorkSphere.Application.Features.Projects;

public interface IProjectService
{
    Task<PagedResult<ProjectDto>> GetProjectsAsync(ProjectQueryParameters query, CancellationToken cancellationToken = default);
    Task<ProjectDto> GetProjectByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ProjectOverviewDto> GetProjectOverviewAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ProjectDto> CreateProjectAsync(CreateProjectRequest request, CancellationToken cancellationToken = default);
    Task<ProjectDto> UpdateProjectAsync(Guid id, UpdateProjectRequest request, CancellationToken cancellationToken = default);
    Task AddMemberAsync(Guid projectId, AddProjectMemberRequest request, CancellationToken cancellationToken = default);
}

public class ProjectService : IProjectService
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;

    public ProjectService(IApplicationDbContext context, ICurrentUserService currentUser, IAuditService auditService)
    {
        _context = context;
        _currentUser = currentUser;
        _auditService = auditService;
    }

    public async Task<PagedResult<ProjectDto>> GetProjectsAsync(ProjectQueryParameters query, CancellationToken cancellationToken = default)
    {
        var q = _context.Projects.AsNoTracking().AsQueryable();

        if (!IsGlobalAdmin())
        {
            var currentUserId = _currentUser.UserId;
            q = q.Where(p => p.Members.Any(m => m.UserId == currentUserId));
        }

        if (query.Status.HasValue)
            q = q.Where(p => p.Status == query.Status.Value);

        if (query.Priority.HasValue)
            q = q.Where(p => p.Priority == query.Priority.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(p => p.Name.ToLower().Contains(term) || p.Code.ToLower().Contains(term));
        }

        var desc = !string.Equals(query.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        q = query.SortBy?.ToLowerInvariant() switch
        {
            "name" => desc ? q.OrderByDescending(p => p.Name) : q.OrderBy(p => p.Name),
            "startdate" => desc ? q.OrderByDescending(p => p.StartDate) : q.OrderBy(p => p.StartDate),
            "priority" => desc ? q.OrderByDescending(p => p.Priority) : q.OrderBy(p => p.Priority),
            _ => desc ? q.OrderByDescending(p => p.CreatedAt) : q.OrderBy(p => p.CreatedAt)
        };

        return await q
            .Select(p => new ProjectDto(
                p.Id,
                p.Name,
                p.Code,
                p.Description,
                p.StartDate,
                p.EndDate,
                p.Budget,
                p.Priority,
                p.Status,
                Convert.ToBase64String(p.RowVersion),
                p.Members.Count,
                p.Tasks.Count,
                p.CreatedAt))
            .ToPagedResultAsync(query.Page, query.PageSize, cancellationToken);
    }

    public async Task<ProjectDto> GetProjectByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await EnsureProjectAccessAsync(id, cancellationToken);

        var project = await _context.Projects
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new ProjectDto(
                p.Id,
                p.Name,
                p.Code,
                p.Description,
                p.StartDate,
                p.EndDate,
                p.Budget,
                p.Priority,
                p.Status,
                Convert.ToBase64String(p.RowVersion),
                p.Members.Count,
                p.Tasks.Count,
                p.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return project ?? throw new NotFoundException(nameof(Project), id);
    }

    public async Task<ProjectOverviewDto> GetProjectOverviewAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await EnsureProjectAccessAsync(id, cancellationToken);

        var project = await _context.Projects
            .AsNoTracking()
            .Include(p => p.Members)
                .ThenInclude(m => m.User)
            .Include(p => p.Tasks)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Project), id);

        var now = DateTime.UtcNow;
        var totalTasks = project.Tasks.Count;
        var completedTasks = project.Tasks.Count(t => t.Status == WorkTaskStatus.Done);
        var inProgressTasks = project.Tasks.Count(t => t.Status == WorkTaskStatus.InProgress);
        var overdueTasks = project.Tasks.Count(t => t.Status != WorkTaskStatus.Done && t.DueDate.HasValue && t.DueDate < now);
        var completionPct = totalTasks > 0 ? Math.Round((double)completedTasks / totalTasks * 100, 2) : 0;

        var members = project.Members
            .Select(m => new ProjectMemberDto(m.UserId, m.User.FullName, m.User.Email, m.Role, m.JoinedAt))
            .ToList();

        return new ProjectOverviewDto(
            project.Id,
            project.Name,
            project.Code,
            project.Status,
            project.Priority,
            project.StartDate,
            project.EndDate,
            project.Budget,
            totalTasks,
            completedTasks,
            inProgressTasks,
            overdueTasks,
            completionPct,
            project.Tasks.Sum(t => t.EstimatedHours),
            project.Tasks.Sum(t => t.ActualHours),
            members);
    }

    public async Task<ProjectDto> CreateProjectAsync(CreateProjectRequest request, CancellationToken cancellationToken = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await _context.Projects.AnyAsync(p => p.Code == code, cancellationToken))
        {
            throw new ConflictException($"Project code '{code}' already exists.");
        }

        var pmUserId = request.ProjectManagerUserId ?? _currentUser.UserId
            ?? throw new BadRequestException("ProjectManagerUserId is required.");

        if (!await _context.Users.AnyAsync(u => u.Id == pmUserId, cancellationToken))
        {
            throw new NotFoundException(nameof(User), pmUserId);
        }

        var memberIds = request.MemberUserIds?.Where(id => id != pmUserId).Distinct().ToList() ?? new List<Guid>();
        if (memberIds.Count > 0)
        {
            var existingUsersCount = await _context.Users.CountAsync(u => memberIds.Contains(u.Id), cancellationToken);
            if (existingUsersCount != memberIds.Count)
            {
                throw new NotFoundException("One or more specified member users were not found.");
            }
        }

        // Multi-step transactional creation (Section 3.4 & 8.2)
        using var transaction = _context.SupportsTransactions
            ? await _context.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var project = new Project
            {
                Name = request.Name.Trim(),
                Code = code,
                Description = request.Description?.Trim(),
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                Budget = request.Budget,
                Priority = request.Priority,
                Status = request.Status,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = _currentUser.Email
            };

            _context.Projects.Add(project);

            _context.ProjectMembers.Add(new ProjectMember
            {
                ProjectId = project.Id,
                UserId = pmUserId,
                Role = ProjectMemberRole.ProjectManager,
                JoinedAt = DateTime.UtcNow
            });

            foreach (var memberId in memberIds)
            {
                _context.ProjectMembers.Add(new ProjectMember
                {
                    ProjectId = project.Id,
                    UserId = memberId,
                    Role = ProjectMemberRole.Member,
                    JoinedAt = DateTime.UtcNow
                });
            }

            if (request.CreateDefaultTask)
            {
                var defaultTask = new WorkTask
                {
                    ProjectId = project.Id,
                    Title = $"Project Kickoff: {project.Name}",
                    Description = "Initial project setup and kickoff milestone.",
                    Status = WorkTaskStatus.ToDo,
                    Priority = TaskPriority.Medium,
                    EstimatedHours = 4,
                    DueDate = project.StartDate.AddDays(7),
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = _currentUser.Email
                };
                _context.Tasks.Add(defaultTask);
                _context.TaskAssignees.Add(new TaskAssignee
                {
                    TaskId = defaultTask.Id,
                    UserId = pmUserId,
                    AssignedBy = _currentUser.Email ?? "System"
                });
            }

            await _context.SaveChangesAsync(cancellationToken);

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            await _auditService.LogAsync(AuditAction.Create, nameof(Project), project.Id.ToString(),
                newValues: new { project.Code, project.Name, MemberCount = 1 + memberIds.Count },
                cancellationToken: cancellationToken);

            return await GetProjectByIdAsync(project.Id, cancellationToken);
        }
        catch
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }
            throw;
        }
    }

    public async Task<ProjectDto> UpdateProjectAsync(Guid id, UpdateProjectRequest request, CancellationToken cancellationToken = default)
    {
        await EnsureProjectAccessAsync(id, cancellationToken);

        var project = await _context.Projects.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(Project), id);

        if (!string.IsNullOrWhiteSpace(request.RowVersion))
        {
            var clientRowVersion = Convert.FromBase64String(request.RowVersion);
            if (!project.RowVersion.SequenceEqual(clientRowVersion))
            {
                throw new ConflictException("The project was modified by another user. Please reload and try again.");
            }
        }

        var oldValues = new { project.Name, project.Status, project.Priority, project.Budget };

        project.Name = request.Name.Trim();
        project.Description = request.Description?.Trim();
        project.StartDate = request.StartDate;
        project.EndDate = request.EndDate;
        project.Budget = request.Budget;
        project.Priority = request.Priority;
        project.Status = request.Status;
        project.UpdatedAt = DateTime.UtcNow;
        project.UpdatedBy = _currentUser.Email;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("The project was modified by another user. Please reload and try again.");
        }

        await _auditService.LogAsync(AuditAction.Update, nameof(Project), project.Id.ToString(),
            oldValues: oldValues, newValues: new { project.Name, project.Status, project.Priority, project.Budget },
            cancellationToken: cancellationToken);

        return await GetProjectByIdAsync(project.Id, cancellationToken);
    }

    public async Task AddMemberAsync(Guid projectId, AddProjectMemberRequest request, CancellationToken cancellationToken = default)
    {
        await EnsureProjectAccessAsync(projectId, cancellationToken);

        if (!await _context.Projects.AnyAsync(p => p.Id == projectId, cancellationToken))
            throw new NotFoundException(nameof(Project), projectId);

        if (!await _context.Users.AnyAsync(u => u.Id == request.UserId, cancellationToken))
            throw new NotFoundException(nameof(User), request.UserId);

        var existing = await _context.ProjectMembers
            .FirstOrDefaultAsync(pm => pm.ProjectId == projectId && pm.UserId == request.UserId, cancellationToken);

        if (existing is not null)
        {
            throw new ConflictException("User is already a member of this project.");
        }

        _context.ProjectMembers.Add(new ProjectMember
        {
            ProjectId = projectId,
            UserId = request.UserId,
            Role = request.Role,
            JoinedAt = DateTime.UtcNow
        });

        _context.Notifications.Add(new Notification
        {
            UserId = request.UserId,
            Title = "Added to Project",
            Message = $"You have been added to project ({projectId}) as {request.Role}.",
            Type = NotificationType.ProjectMemberAdded,
            ReferenceId = projectId,
            ReferenceType = nameof(Project),
            IdempotencyKey = $"project-member-{projectId}-{request.UserId}"
        });

        await _context.SaveChangesAsync(cancellationToken);
    }

    private bool IsGlobalAdmin() =>
        _currentUser.IsInRole(SystemRoles.SuperAdmin) || _currentUser.IsInRole(SystemRoles.Admin);

    private async Task EnsureProjectAccessAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var projectExists = await _context.Projects.AnyAsync(p => p.Id == projectId, cancellationToken);
        if (!projectExists)
            throw new NotFoundException(nameof(Project), projectId);

        if (IsGlobalAdmin())
            return;

        var userId = _currentUser.UserId ?? throw new UnauthorizedException();
        var isMember = await _context.ProjectMembers.AnyAsync(pm => pm.ProjectId == projectId && pm.UserId == userId, cancellationToken);
        if (!isMember)
            throw new ForbiddenException("You do not have access to this project.");
    }
}
