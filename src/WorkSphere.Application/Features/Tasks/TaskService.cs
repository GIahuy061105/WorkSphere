using Microsoft.EntityFrameworkCore;
using WorkSphere.Application.Common.Exceptions;
using WorkSphere.Application.Common.Interfaces;
using WorkSphere.Application.Common.Models;
using WorkSphere.Domain.Entities;
using WorkSphere.Domain.Enums;

namespace WorkSphere.Application.Features.Tasks;

public interface ITaskService
{
    Task<PagedResult<TaskDto>> GetTasksAsync(TaskQueryParameters query, CancellationToken cancellationToken = default);
    Task<TaskDto> GetTaskByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<TaskDto> CreateTaskAsync(CreateTaskRequest request, CancellationToken cancellationToken = default);
    Task<TaskDto> UpdateTaskAsync(Guid id, UpdateTaskRequest request, CancellationToken cancellationToken = default);
    Task<TaskDto> ChangeStatusAsync(Guid id, ChangeTaskStatusRequest request, CancellationToken cancellationToken = default);
    Task AssignTaskAsync(Guid id, AssignTaskRequest request, CancellationToken cancellationToken = default);
    Task<TaskCommentDto> AddCommentAsync(Guid id, AddTaskCommentRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TaskHistoryDto>> GetHistoryAsync(Guid id, CancellationToken cancellationToken = default);
    Task<SubtaskDto> AddSubtaskAsync(Guid taskId, AddSubtaskRequest request, CancellationToken cancellationToken = default);
    Task<SubtaskDto> ToggleSubtaskAsync(Guid taskId, Guid subtaskId, CancellationToken cancellationToken = default);
    Task AddDependencyAsync(Guid taskId, AddTaskDependencyRequest request, CancellationToken cancellationToken = default);
    Task LogTimeAsync(Guid taskId, LogTimeEntryRequest request, CancellationToken cancellationToken = default);
}

public class TaskService : ITaskService
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _auditService;

    public TaskService(IApplicationDbContext context, ICurrentUserService currentUser, IAuditService auditService)
    {
        _context = context;
        _currentUser = currentUser;
        _auditService = auditService;
    }

    public async Task<PagedResult<TaskDto>> GetTasksAsync(TaskQueryParameters query, CancellationToken cancellationToken = default)
    {
        var q = _context.Tasks.AsNoTracking().AsQueryable();

        if (query.ProjectId.HasValue)
            q = q.Where(t => t.ProjectId == query.ProjectId.Value);

        if (query.AssigneeId.HasValue)
            q = q.Where(t => t.Assignees.Any(a => a.UserId == query.AssigneeId.Value));

        if (query.Status.HasValue)
            q = q.Where(t => t.Status == query.Status.Value);

        if (query.Priority.HasValue)
            q = q.Where(t => t.Priority == query.Priority.Value);

        if (query.OverdueOnly == true)
        {
            var now = DateTime.UtcNow;
            q = q.Where(t => t.Status != WorkTaskStatus.Done && t.DueDate.HasValue && t.DueDate < now);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            q = q.Where(t => t.Title.ToLower().Contains(term) || (t.Description != null && t.Description.ToLower().Contains(term)));
        }

        var desc = !string.Equals(query.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        q = query.SortBy?.ToLowerInvariant() switch
        {
            "title" => desc ? q.OrderByDescending(t => t.Title) : q.OrderBy(t => t.Title),
            "duedate" => desc ? q.OrderByDescending(t => t.DueDate) : q.OrderBy(t => t.DueDate),
            "priority" => desc ? q.OrderByDescending(t => t.Priority) : q.OrderBy(t => t.Priority),
            "status" => desc ? q.OrderByDescending(t => t.Status) : q.OrderBy(t => t.Status),
            _ => desc ? q.OrderByDescending(t => t.CreatedAt) : q.OrderBy(t => t.CreatedAt)
        };

        return await q
            .Select(t => new TaskDto(
                t.Id,
                t.ProjectId,
                t.Project.Name,
                t.Title,
                t.Description,
                t.Status,
                t.Priority,
                t.EstimatedHours,
                t.ActualHours,
                t.DueDate,
                t.CompletedAt,
                Convert.ToBase64String(t.RowVersion),
                t.Assignees.Select(a => new TaskAssigneeDto(a.UserId, a.User.FullName, a.User.Email, a.AssignedAt)).ToList(),
                t.Subtasks.OrderBy(s => s.SortOrder).Select(s => new SubtaskDto(s.Id, s.Title, s.IsCompleted, s.SortOrder)).ToList(),
                t.CreatedAt))
            .ToPagedResultAsync(query.Page, query.PageSize, cancellationToken);
    }

    public async Task<TaskDto> GetTaskByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var task = await _context.Tasks
            .AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => new TaskDto(
                t.Id,
                t.ProjectId,
                t.Project.Name,
                t.Title,
                t.Description,
                t.Status,
                t.Priority,
                t.EstimatedHours,
                t.ActualHours,
                t.DueDate,
                t.CompletedAt,
                Convert.ToBase64String(t.RowVersion),
                t.Assignees.Select(a => new TaskAssigneeDto(a.UserId, a.User.FullName, a.User.Email, a.AssignedAt)).ToList(),
                t.Subtasks.OrderBy(s => s.SortOrder).Select(s => new SubtaskDto(s.Id, s.Title, s.IsCompleted, s.SortOrder)).ToList(),
                t.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return task ?? throw new NotFoundException(nameof(WorkTask), id);
    }

    public async Task<TaskDto> CreateTaskAsync(CreateTaskRequest request, CancellationToken cancellationToken = default)
    {
        if (!await _context.Projects.AnyAsync(p => p.Id == request.ProjectId, cancellationToken))
            throw new NotFoundException(nameof(Project), request.ProjectId);

        var task = new WorkTask
        {
            ProjectId = request.ProjectId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            Status = WorkTaskStatus.ToDo,
            Priority = request.Priority,
            EstimatedHours = request.EstimatedHours,
            DueDate = request.DueDate,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = _currentUser.Email
        };

        _context.Tasks.Add(task);

        if (request.AssigneeUserIds is { Count: > 0 })
        {
            var validUsers = await _context.Users
                .Where(u => request.AssigneeUserIds.Contains(u.Id))
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);

            foreach (var uid in validUsers.Distinct())
            {
                _context.TaskAssignees.Add(new TaskAssignee
                {
                    TaskId = task.Id,
                    UserId = uid,
                    AssignedBy = _currentUser.Email ?? "System"
                });

                _context.Notifications.Add(new Notification
                {
                    UserId = uid,
                    Title = "New Task Assigned",
                    Message = $"You have been assigned to task '{task.Title}'.",
                    Type = NotificationType.TaskAssigned,
                    ReferenceId = task.Id,
                    ReferenceType = nameof(WorkTask),
                    IdempotencyKey = $"task-assigned-{task.Id}-{uid}"
                });
            }
        }

        if (request.SubtaskTitles is { Count: > 0 })
        {
            for (int i = 0; i < request.SubtaskTitles.Count; i++)
            {
                _context.Subtasks.Add(new Subtask
                {
                    TaskId = task.Id,
                    Title = request.SubtaskTitles[i].Trim(),
                    SortOrder = i + 1,
                    CreatedBy = _currentUser.Email
                });
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        await _auditService.LogAsync(AuditAction.Create, nameof(WorkTask), task.Id.ToString(),
            newValues: new { task.Title, task.ProjectId, task.Priority }, cancellationToken: cancellationToken);

        return await GetTaskByIdAsync(task.Id, cancellationToken);
    }

    public async Task<TaskDto> UpdateTaskAsync(Guid id, UpdateTaskRequest request, CancellationToken cancellationToken = default)
    {
        var task = await _context.Tasks.FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(WorkTask), id);

        byte[] clientRowVersion;
        try
        {
            clientRowVersion = Convert.FromBase64String(request.RowVersion);
        }
        catch (FormatException)
        {
            throw new BadRequestException("Invalid RowVersion format.");
        }

        if (!task.RowVersion.SequenceEqual(clientRowVersion))
        {
            throw new ConflictException("This task was updated by another user. Please reload the latest version and try again.");
        }

        var changedById = _currentUser.UserId ?? Guid.Empty;
        if (task.Title != request.Title.Trim())
        {
            AddTaskHistory(task.Id, changedById, nameof(WorkTask.Title), task.Title, request.Title.Trim());
            task.Title = request.Title.Trim();
        }

        if (task.DueDate != request.DueDate)
        {
            AddTaskHistory(task.Id, changedById, nameof(WorkTask.DueDate), task.DueDate?.ToString("O"), request.DueDate?.ToString("O"));
            task.DueDate = request.DueDate;
        }

        if (task.Priority != request.Priority)
        {
            AddTaskHistory(task.Id, changedById, nameof(WorkTask.Priority), task.Priority.ToString(), request.Priority.ToString());
            task.Priority = request.Priority;
        }

        task.Description = request.Description?.Trim();
        task.EstimatedHours = request.EstimatedHours;
        task.UpdatedAt = DateTime.UtcNow;
        task.UpdatedBy = _currentUser.Email;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("This task was updated by another user. Please reload the latest version and try again.");
        }

        return await GetTaskByIdAsync(task.Id, cancellationToken);
    }

    public async Task<TaskDto> ChangeStatusAsync(Guid id, ChangeTaskStatusRequest request, CancellationToken cancellationToken = default)
    {
        var task = await _context.Tasks
            .Include(t => t.Subtasks)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(WorkTask), id);

        if (request.Status == WorkTaskStatus.Done && task.Subtasks.Any(s => !s.IsCompleted))
        {
            throw new BadRequestException("Cannot mark task as Done while there are incomplete subtasks.");
        }

        var oldStatus = task.Status;
        if (oldStatus != request.Status)
        {
            task.Status = request.Status;
            task.CompletedAt = request.Status == WorkTaskStatus.Done ? DateTime.UtcNow : null;
            task.UpdatedAt = DateTime.UtcNow;
            task.UpdatedBy = _currentUser.Email;

            AddTaskHistory(task.Id, _currentUser.UserId ?? Guid.Empty, nameof(WorkTask.Status),
                oldStatus.ToString(), request.Status.ToString());

            await _context.SaveChangesAsync(cancellationToken);
        }

        return await GetTaskByIdAsync(task.Id, cancellationToken);
    }

    public async Task AssignTaskAsync(Guid id, AssignTaskRequest request, CancellationToken cancellationToken = default)
    {
        var task = await _context.Tasks
            .Include(t => t.Assignees)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(WorkTask), id);

        var validUserIds = await _context.Users
            .Where(u => request.UserIds.Contains(u.Id))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        if (validUserIds.Count == 0)
            throw new BadRequestException("No valid user IDs provided.");

        var existingIds = task.Assignees.Select(a => a.UserId).ToHashSet();
        foreach (var uid in validUserIds.Distinct().Where(uid => !existingIds.Contains(uid)))
        {
            _context.TaskAssignees.Add(new TaskAssignee
            {
                TaskId = task.Id,
                UserId = uid,
                AssignedBy = _currentUser.Email ?? "System"
            });

            _context.Notifications.Add(new Notification
            {
                UserId = uid,
                Title = "Task Assigned",
                Message = $"You have been assigned to task '{task.Title}'.",
                Type = NotificationType.TaskAssigned,
                ReferenceId = task.Id,
                ReferenceType = nameof(WorkTask),
                IdempotencyKey = $"task-assign-{task.Id}-{uid}-{DateTime.UtcNow:yyyyMMddHHmm}"
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<TaskCommentDto> AddCommentAsync(Guid id, AddTaskCommentRequest request, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedException();
        var task = await _context.Tasks
            .Include(t => t.Assignees)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new NotFoundException(nameof(WorkTask), id);

        var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException(nameof(User), userId);

        var comment = new TaskComment
        {
            TaskId = id,
            AuthorId = userId,
            Content = request.Content.Trim(),
            CreatedAt = DateTime.UtcNow,
            CreatedBy = user.Email
        };

        _context.TaskComments.Add(comment);

        foreach (var assignee in task.Assignees.Where(a => a.UserId != userId))
        {
            _context.Notifications.Add(new Notification
            {
                UserId = assignee.UserId,
                Title = "New Comment on Task",
                Message = $"{user.FullName} commented on '{task.Title}'.",
                Type = NotificationType.TaskCommented,
                ReferenceId = task.Id,
                ReferenceType = nameof(WorkTask),
                IdempotencyKey = $"task-comment-{comment.Id}-{assignee.UserId}"
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        return new TaskCommentDto(comment.Id, userId, user.FullName, comment.Content, comment.CreatedAt);
    }

    public async Task<IReadOnlyList<TaskHistoryDto>> GetHistoryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!await _context.Tasks.AnyAsync(t => t.Id == id, cancellationToken))
            throw new NotFoundException(nameof(WorkTask), id);

        return await _context.TaskHistories
            .AsNoTracking()
            .Where(h => h.TaskId == id)
            .OrderByDescending(h => h.ChangedAt)
            .Select(h => new TaskHistoryDto(
                h.Id,
                h.ChangedById,
                h.ChangedBy.FullName,
                h.FieldName,
                h.OldValue,
                h.NewValue,
                h.ChangedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<SubtaskDto> AddSubtaskAsync(Guid taskId, AddSubtaskRequest request, CancellationToken cancellationToken = default)
    {
        if (!await _context.Tasks.AnyAsync(t => t.Id == taskId, cancellationToken))
            throw new NotFoundException(nameof(WorkTask), taskId);

        var subtask = new Subtask
        {
            TaskId = taskId,
            Title = request.Title.Trim(),
            SortOrder = request.SortOrder,
            CreatedBy = _currentUser.Email
        };
        _context.Subtasks.Add(subtask);
        await _context.SaveChangesAsync(cancellationToken);
        return new SubtaskDto(subtask.Id, subtask.Title, subtask.IsCompleted, subtask.SortOrder);
    }

    public async Task<SubtaskDto> ToggleSubtaskAsync(Guid taskId, Guid subtaskId, CancellationToken cancellationToken = default)
    {
        var subtask = await _context.Subtasks
            .FirstOrDefaultAsync(s => s.Id == subtaskId && s.TaskId == taskId, cancellationToken)
            ?? throw new NotFoundException(nameof(Subtask), subtaskId);

        subtask.IsCompleted = !subtask.IsCompleted;
        subtask.UpdatedAt = DateTime.UtcNow;
        subtask.UpdatedBy = _currentUser.Email;

        await _context.SaveChangesAsync(cancellationToken);
        return new SubtaskDto(subtask.Id, subtask.Title, subtask.IsCompleted, subtask.SortOrder);
    }

    public async Task AddDependencyAsync(Guid taskId, AddTaskDependencyRequest request, CancellationToken cancellationToken = default)
    {
        if (taskId == request.DependsOnTaskId)
            throw new BadRequestException("A task cannot depend on itself.");

        var task = await _context.Tasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == taskId, cancellationToken)
            ?? throw new NotFoundException(nameof(WorkTask), taskId);

        var dependsOn = await _context.Tasks.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.DependsOnTaskId, cancellationToken)
            ?? throw new NotFoundException(nameof(WorkTask), request.DependsOnTaskId);

        if (await _context.TaskDependencies.AnyAsync(d => d.TaskId == taskId && d.DependsOnTaskId == request.DependsOnTaskId, cancellationToken))
            throw new ConflictException("This task dependency already exists.");

        // Cycle detection: check if taskId is reachable from request.DependsOnTaskId
        if (await CreatesCycleAsync(taskId, request.DependsOnTaskId, cancellationToken))
            throw new BadRequestException("Adding this dependency would create a circular dependency.");

        _context.TaskDependencies.Add(new TaskDependency
        {
            TaskId = taskId,
            DependsOnTaskId = request.DependsOnTaskId,
            DependencyType = request.DependencyType
        });

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task LogTimeAsync(Guid taskId, LogTimeEntryRequest request, CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedException();
        var task = await _context.Tasks.FirstOrDefaultAsync(t => t.Id == taskId, cancellationToken)
            ?? throw new NotFoundException(nameof(WorkTask), taskId);

        _context.TimeEntries.Add(new TimeEntry
        {
            TaskId = taskId,
            UserId = userId,
            Hours = request.Hours,
            WorkDate = request.WorkDate,
            Description = request.Description?.Trim()
        });

        task.ActualHours += request.Hours;
        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task<bool> CreatesCycleAsync(Guid targetTaskId, Guid startNodeId, CancellationToken cancellationToken)
    {
        var allDeps = await _context.TaskDependencies
            .AsNoTracking()
            .Select(d => new { d.TaskId, d.DependsOnTaskId })
            .ToListAsync(cancellationToken);

        var visited = new HashSet<Guid>();
        var queue = new Queue<Guid>();
        queue.Enqueue(startNodeId);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == targetTaskId)
                return true;

            if (!visited.Add(current))
                continue;

            foreach (var next in allDeps.Where(d => d.TaskId == current).Select(d => d.DependsOnTaskId))
            {
                if (!visited.Contains(next))
                    queue.Enqueue(next);
            }
        }

        return false;
    }

    private void AddTaskHistory(Guid taskId, Guid changedById, string fieldName, string? oldValue, string? newValue)
    {
        if (changedById == Guid.Empty) return;

        _context.TaskHistories.Add(new TaskHistory
        {
            TaskId = taskId,
            ChangedById = changedById,
            FieldName = fieldName,
            OldValue = oldValue,
            NewValue = newValue,
            ChangedAt = DateTime.UtcNow
        });
    }
}
