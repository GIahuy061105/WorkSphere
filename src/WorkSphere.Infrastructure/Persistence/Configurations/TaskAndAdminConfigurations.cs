using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkSphere.Domain.Entities;

namespace WorkSphere.Infrastructure.Persistence.Configurations;

public class WorkTaskConfiguration : IEntityTypeConfiguration<WorkTask>
{
    public void Configure(EntityTypeBuilder<WorkTask> builder)
    {
        builder.ToTable("Tasks");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Title).IsRequired().HasMaxLength(250);
        builder.Property(t => t.Description).HasMaxLength(4000);
        builder.Property(t => t.EstimatedHours).HasPrecision(10, 2);
        builder.Property(t => t.ActualHours).HasPrecision(10, 2);
        builder.Property(t => t.RowVersion).IsConcurrencyToken().ValueGeneratedNever();

        builder.HasIndex(t => t.ProjectId);
        builder.HasIndex(t => new { t.ProjectId, t.Status, t.DueDate });
        builder.HasIndex(t => t.DueDate);

        builder.HasOne(t => t.Project).WithMany(p => p.Tasks).HasForeignKey(t => t.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class TaskAssigneeConfiguration : IEntityTypeConfiguration<TaskAssignee>
{
    public void Configure(EntityTypeBuilder<TaskAssignee> builder)
    {
        builder.ToTable("TaskAssignees");
        builder.HasKey(ta => new { ta.TaskId, ta.UserId });
        builder.HasIndex(ta => ta.UserId);
        builder.HasOne(ta => ta.Task).WithMany(t => t.Assignees).HasForeignKey(ta => ta.TaskId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(ta => ta.User).WithMany(u => u.TaskAssignments).HasForeignKey(ta => ta.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class SubtaskConfiguration : IEntityTypeConfiguration<Subtask>
{
    public void Configure(EntityTypeBuilder<Subtask> builder)
    {
        builder.ToTable("Subtasks");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Title).IsRequired().HasMaxLength(250);
        builder.HasOne(s => s.Task).WithMany(t => t.Subtasks).HasForeignKey(s => s.TaskId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class TaskDependencyConfiguration : IEntityTypeConfiguration<TaskDependency>
{
    public void Configure(EntityTypeBuilder<TaskDependency> builder)
    {
        builder.ToTable("TaskDependencies");
        builder.HasKey(td => td.Id);
        builder.HasIndex(td => new { td.TaskId, td.DependsOnTaskId }).IsUnique();
        builder.HasOne(td => td.Task).WithMany(t => t.Dependencies).HasForeignKey(td => td.TaskId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(td => td.DependsOnTask).WithMany(t => t.DependentTasks).HasForeignKey(td => td.DependsOnTaskId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TaskCommentConfiguration : IEntityTypeConfiguration<TaskComment>
{
    public void Configure(EntityTypeBuilder<TaskComment> builder)
    {
        builder.ToTable("TaskComments");
        builder.HasKey(tc => tc.Id);
        builder.Property(tc => tc.Content).IsRequired().HasMaxLength(2000);
        builder.HasOne(tc => tc.Task).WithMany(t => t.Comments).HasForeignKey(tc => tc.TaskId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(tc => tc.Author).WithMany().HasForeignKey(tc => tc.AuthorId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TaskAttachmentConfiguration : IEntityTypeConfiguration<TaskAttachment>
{
    public void Configure(EntityTypeBuilder<TaskAttachment> builder)
    {
        builder.ToTable("TaskAttachments");
        builder.HasKey(ta => ta.Id);
        builder.Property(ta => ta.FileName).IsRequired().HasMaxLength(255);
        builder.Property(ta => ta.FileUrl).IsRequired().HasMaxLength(1000);
        builder.Property(ta => ta.ContentType).IsRequired().HasMaxLength(100);
        builder.HasOne(ta => ta.Task).WithMany(t => t.Attachments).HasForeignKey(ta => ta.TaskId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(ta => ta.UploadedBy).WithMany().HasForeignKey(ta => ta.UploadedById).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TaskHistoryConfiguration : IEntityTypeConfiguration<TaskHistory>
{
    public void Configure(EntityTypeBuilder<TaskHistory> builder)
    {
        builder.ToTable("TaskHistories");
        builder.HasKey(th => th.Id);
        builder.Property(th => th.FieldName).IsRequired().HasMaxLength(100);
        builder.Property(th => th.OldValue).HasMaxLength(1000);
        builder.Property(th => th.NewValue).HasMaxLength(1000);
        builder.HasIndex(th => th.TaskId);
        builder.HasOne(th => th.Task).WithMany(t => t.Histories).HasForeignKey(th => th.TaskId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(th => th.ChangedBy).WithMany().HasForeignKey(th => th.ChangedById).OnDelete(DeleteBehavior.Restrict);
    }
}

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Title).IsRequired().HasMaxLength(200);
        builder.Property(n => n.Message).IsRequired().HasMaxLength(1000);
        builder.Property(n => n.ReferenceType).HasMaxLength(100);
        builder.Property(n => n.IdempotencyKey).HasMaxLength(200);
        builder.HasIndex(n => new { n.UserId, n.IsRead });
        builder.HasIndex(n => n.IdempotencyKey).IsUnique().HasFilter("\"IdempotencyKey\" IS NOT NULL");
        builder.HasOne(n => n.User).WithMany(u => u.Notifications).HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class NotificationPreferenceConfiguration : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(EntityTypeBuilder<NotificationPreference> builder)
    {
        builder.ToTable("NotificationPreferences");
        builder.HasKey(np => np.Id);
        builder.HasIndex(np => np.UserId).IsUnique();
        builder.HasOne(np => np.User).WithOne(u => u.NotificationPreference).HasForeignKey<NotificationPreference>(np => np.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class TimeEntryConfiguration : IEntityTypeConfiguration<TimeEntry>
{
    public void Configure(EntityTypeBuilder<TimeEntry> builder)
    {
        builder.ToTable("TimeEntries");
        builder.HasKey(te => te.Id);
        builder.Property(te => te.Hours).HasPrecision(6, 2);
        builder.Property(te => te.Description).HasMaxLength(500);
        builder.HasIndex(te => new { te.TaskId, te.UserId });
        builder.HasOne(te => te.Task).WithMany(t => t.TimeEntries).HasForeignKey(te => te.TaskId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(te => te.User).WithMany().HasForeignKey(te => te.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(al => al.Id);
        builder.Property(al => al.UserEmail).HasMaxLength(256);
        builder.Property(al => al.EntityName).IsRequired().HasMaxLength(100);
        builder.Property(al => al.EntityId).HasMaxLength(100);
        builder.Property(al => al.IpAddress).HasMaxLength(64);
        builder.Property(al => al.CorrelationId).HasMaxLength(100);
        builder.HasIndex(al => al.CreatedAt);
        builder.HasIndex(al => new { al.EntityName, al.Action });
        builder.HasOne(al => al.User).WithMany(u => u.AuditLogs).HasForeignKey(al => al.UserId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    public void Configure(EntityTypeBuilder<SystemSetting> builder)
    {
        builder.ToTable("SystemSettings");
        builder.HasKey(ss => ss.Id);
        builder.Property(ss => ss.Key).IsRequired().HasMaxLength(100);
        builder.Property(ss => ss.Value).IsRequired().HasMaxLength(1000);
        builder.Property(ss => ss.Description).HasMaxLength(500);
        builder.HasIndex(ss => ss.Key).IsUnique();
    }
}
