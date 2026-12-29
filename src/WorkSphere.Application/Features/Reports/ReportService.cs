using Microsoft.EntityFrameworkCore;
using WorkSphere.Application.Common.Interfaces;
using WorkSphere.Domain.Enums;

namespace WorkSphere.Application.Features.Reports;

public interface IReportService
{
    Task<DashboardSummaryDto> GetDashboardAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProjectReportDto>> GetProjectReportsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EmployeeReportDto>> GetEmployeeReportsAsync(Guid? departmentId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OverdueTaskReportDto>> GetOverdueTasksAsync(CancellationToken cancellationToken = default);
}

public class ReportService : IReportService
{
    private readonly IApplicationDbContext _context;
    private readonly ICacheService _cache;

    public ReportService(IApplicationDbContext context, ICacheService cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<DashboardSummaryDto> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        const string cacheKey = "worksphere:reports:dashboard";
        var cached = await _cache.GetAsync<DashboardSummaryDto>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var now = DateTime.UtcNow;
        var activeProjects = await _context.Projects
            .AsNoTracking()
            .CountAsync(p => p.Status == ProjectStatus.Active, cancellationToken);

        var statusCounts = await _context.Tasks
            .AsNoTracking()
            .GroupBy(t => t.Status)
            .Select(g => new TaskStatusCountDto(g.Key, g.Count()))
            .ToListAsync(cancellationToken);

        var totalTasks = statusCounts.Sum(s => s.Count);
        var doneTasks = statusCounts.FirstOrDefault(s => s.Status == WorkTaskStatus.Done)?.Count ?? 0;
        var overdueTasks = await _context.Tasks
            .AsNoTracking()
            .CountAsync(t => t.Status != WorkTaskStatus.Done && t.DueDate.HasValue && t.DueDate < now, cancellationToken);

        var completionRate = totalTasks > 0 ? Math.Round((double)doneTasks / totalTasks * 100, 2) : 0;

        var result = new DashboardSummaryDto(activeProjects, totalTasks, overdueTasks, completionRate, statusCounts);
        await _cache.SetAsync(cacheKey, result, TimeSpan.FromMinutes(2), cancellationToken);
        return result;
    }

    public async Task<IReadOnlyList<ProjectReportDto>> GetProjectReportsAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var raw = await _context.Projects
            .AsNoTracking()
            .Select(p => new
            {
                p.Id,
                p.Code,
                p.Name,
                p.Status,
                TotalTasks = p.Tasks.Count,
                CompletedTasks = p.Tasks.Count(t => t.Status == WorkTaskStatus.Done),
                OverdueTasks = p.Tasks.Count(t => t.Status != WorkTaskStatus.Done && t.DueDate.HasValue && t.DueDate < now),
                EstimatedHours = p.Tasks.Sum(t => t.EstimatedHours),
                ActualHours = p.Tasks.Sum(t => t.ActualHours)
            })
            .OrderByDescending(p => p.TotalTasks)
            .ToListAsync(cancellationToken);

        return raw.Select(p => new ProjectReportDto(
            p.Id,
            p.Code,
            p.Name,
            p.Status,
            p.TotalTasks,
            p.CompletedTasks,
            p.OverdueTasks,
            p.TotalTasks > 0 ? Math.Round((double)p.CompletedTasks / p.TotalTasks * 100, 2) : 0,
            p.EstimatedHours,
            p.ActualHours)).ToList();
    }

    public async Task<IReadOnlyList<EmployeeReportDto>> GetEmployeeReportsAsync(Guid? departmentId = null, CancellationToken cancellationToken = default)
    {
        var q = _context.Employees.AsNoTracking().AsQueryable();
        if (departmentId.HasValue)
            q = q.Where(e => e.DepartmentId == departmentId.Value);

        return await q
            .Select(e => new EmployeeReportDto(
                e.Id,
                e.EmployeeCode,
                e.FullName,
                e.Department.Name,
                e.User != null ? e.User.TaskAssignments.Count : 0,
                e.User != null ? e.User.TaskAssignments.Count(ta => ta.Task.Status == WorkTaskStatus.Done) : 0,
                e.User != null
                    ? _context.TimeEntries.Where(te => te.UserId == e.User.Id).Sum(te => (decimal?)te.Hours) ?? 0
                    : 0))
            .OrderBy(e => e.FullName)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OverdueTaskReportDto>> GetOverdueTasksAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var tasks = await _context.Tasks
            .AsNoTracking()
            .Where(t => t.Status != WorkTaskStatus.Done && t.DueDate.HasValue && t.DueDate < now)
            .OrderBy(t => t.DueDate)
            .Select(t => new
            {
                t.Id,
                t.Title,
                t.ProjectId,
                ProjectName = t.Project.Name,
                t.Priority,
                t.Status,
                DueDate = t.DueDate!.Value
            })
            .ToListAsync(cancellationToken);

        return tasks.Select(t => new OverdueTaskReportDto(
            t.Id,
            t.Title,
            t.ProjectId,
            t.ProjectName,
            t.Priority,
            t.Status,
            t.DueDate,
            Math.Max(1, (int)Math.Floor((now - t.DueDate).TotalDays)))).ToList();
    }
}
