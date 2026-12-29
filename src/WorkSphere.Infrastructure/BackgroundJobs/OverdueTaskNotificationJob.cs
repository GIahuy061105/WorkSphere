using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using WorkSphere.Application.Common.Interfaces;
using WorkSphere.Domain.Entities;
using WorkSphere.Domain.Enums;
using WorkSphere.Infrastructure.Persistence;

namespace WorkSphere.Infrastructure.BackgroundJobs;

public class OverdueTaskNotificationJob
{
    private readonly WorkSphereDbContext _context;
    private readonly IEmailService _emailService;
    private readonly ILogger<OverdueTaskNotificationJob> _logger;

    public OverdueTaskNotificationJob(
        WorkSphereDbContext context,
        IEmailService emailService,
        ILogger<OverdueTaskNotificationJob> logger)
    {
        _context = context;
        _emailService = emailService;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var todayKey = now.ToString("yyyyMMdd");

        var overdueTasks = await _context.Tasks
            .Include(t => t.Assignees)
                .ThenInclude(a => a.User)
            .Where(t => t.Status != WorkTaskStatus.Done && t.DueDate.HasValue && t.DueDate < now)
            .ToListAsync(cancellationToken);

        foreach (var task in overdueTasks)
        {
            foreach (var assignee in task.Assignees)
            {
                var idempotencyKey = $"overdue-{task.Id}-{assignee.UserId}-{todayKey}";
                var alreadySent = await _context.Notifications
                    .AnyAsync(n => n.IdempotencyKey == idempotencyKey, cancellationToken);

                if (alreadySent)
                    continue;

                var notification = new Notification
                {
                    UserId = assignee.UserId,
                    Title = "Task Overdue Reminder",
                    Message = $"Task '{task.Title}' was due on {task.DueDate:yyyy-MM-dd HH:mm} UTC.",
                    Type = NotificationType.TaskOverdue,
                    ReferenceId = task.Id,
                    ReferenceType = nameof(WorkTask),
                    DeliveryStatus = NotificationDeliveryStatus.Pending,
                    IdempotencyKey = idempotencyKey
                };

                _context.Notifications.Add(notification);

                try
                {
                    await _emailService.SendEmailAsync(
                        assignee.User.Email,
                        $"[WorkSphere] Overdue Task: {task.Title}",
                        $"<p>Hello {assignee.User.FullName},</p><p>Your task <strong>{task.Title}</strong> is overdue (due {task.DueDate:yyyy-MM-dd}).</p>",
                        cancellationToken);

                    notification.DeliveryStatus = NotificationDeliveryStatus.Sent;
                }
                catch (Exception ex)
                {
                    notification.DeliveryStatus = NotificationDeliveryStatus.Failed;
                    notification.RetryCount++;
                    _logger.LogError(ex, "Failed to send overdue notification email for task {TaskId} to {Email}",
                        task.Id, assignee.User.Email);
                }

                await _context.SaveChangesAsync(cancellationToken);
            }
        }

        _logger.LogInformation("OverdueTaskNotificationJob completed. Checked {Count} overdue tasks.", overdueTasks.Count);
    }
}
