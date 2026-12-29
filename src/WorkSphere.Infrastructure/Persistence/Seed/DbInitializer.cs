using Microsoft.EntityFrameworkCore;
using WorkSphere.Application.Common.Interfaces;
using WorkSphere.Domain.Constants;
using WorkSphere.Domain.Entities;
using WorkSphere.Domain.Enums;

namespace WorkSphere.Infrastructure.Persistence.Seed;

public static class DbInitializer
{
    public static async Task SeedAsync(WorkSphereDbContext context, IPasswordHashService passwordHasher)
    {
        // 1. Seed Permissions
        var existingPermCodes = await context.Permissions.Select(p => p.Code).ToListAsync();
        var missingPerms = Permissions.All
            .Where(p => !existingPermCodes.Contains(p.Code))
            .Select(p => new Permission
            {
                Code = p.Code,
                Name = p.Name,
                Module = p.Module,
                Description = $"Allows user to {p.Name.ToLowerInvariant()}"
            })
            .ToList();

        if (missingPerms.Count > 0)
        {
            context.Permissions.AddRange(missingPerms);
            await context.SaveChangesAsync();
        }

        var allPermissions = await context.Permissions.ToListAsync();

        // 2. Seed Roles
        var roleDefinitions = new Dictionary<string, string[]>
        {
            [SystemRoles.SuperAdmin] = allPermissions.Select(p => p.Code).ToArray(),
            [SystemRoles.Admin] = allPermissions.Where(p => p.Code != Permissions.SystemSettingsManage).Select(p => p.Code).ToArray(),
            [SystemRoles.ProjectManager] = new[]
            {
                Permissions.EmployeesView,
                Permissions.ProjectsView, Permissions.ProjectsCreate, Permissions.ProjectsUpdate, Permissions.ProjectsManageMembers,
                Permissions.TasksView, Permissions.TasksCreate, Permissions.TasksUpdate, Permissions.TasksAssign, Permissions.TasksComplete,
                Permissions.ReportsView, Permissions.ReportsExport
            },
            [SystemRoles.TeamLeader] = new[]
            {
                Permissions.EmployeesView,
                Permissions.ProjectsView,
                Permissions.TasksView, Permissions.TasksCreate, Permissions.TasksUpdate, Permissions.TasksAssign, Permissions.TasksComplete,
                Permissions.ReportsView
            },
            [SystemRoles.Employee] = new[]
            {
                Permissions.EmployeesView,
                Permissions.ProjectsView,
                Permissions.TasksView, Permissions.TasksUpdate, Permissions.TasksComplete
            }
        };

        var existingRoles = await context.Roles.Include(r => r.RolePermissions).ToListAsync();
        foreach (var (roleName, permCodes) in roleDefinitions)
        {
            var normalized = roleName.ToUpperInvariant();
            var role = existingRoles.FirstOrDefault(r => r.NormalizedName == normalized);
            if (role is null)
            {
                role = new Role
                {
                    Name = roleName,
                    NormalizedName = normalized,
                    Description = $"System {roleName} role",
                    IsSystemRole = true,
                    CreatedBy = "System"
                };
                context.Roles.Add(role);
                await context.SaveChangesAsync();

                foreach (var perm in allPermissions.Where(p => permCodes.Contains(p.Code)))
                {
                    context.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = perm.Id });
                }
                await context.SaveChangesAsync();
            }
        }

        // 3. Seed Default Departments
        if (!await context.Departments.AnyAsync())
        {
            context.Departments.AddRange(
                new Department { Name = "Engineering", Code = "ENG", Description = "Software Engineering & Architecture", CreatedBy = "System" },
                new Department { Name = "Human Resources", Code = "HR", Description = "People Operations & Talent", CreatedBy = "System" },
                new Department { Name = "Operations", Code = "OPS", Description = "Business & IT Operations", CreatedBy = "System" }
            );
            await context.SaveChangesAsync();
        }

        var engDept = await context.Departments.FirstAsync(d => d.Code == "ENG");
        var hrDept = await context.Departments.FirstAsync(d => d.Code == "HR");
        var opsDept = await context.Departments.FirstAsync(d => d.Code == "OPS");

        // 4. Seed Default Users & Employees
        await SeedUserAsync(context, passwordHasher, "admin@worksphere.local", "Admin@123", "System Administrator",
            SystemRoles.SuperAdmin, engDept.Id, "EMP-001", "Platform Administrator");

        await SeedUserAsync(context, passwordHasher, "pm@worksphere.local", "Pm@12345", "Project Manager",
            SystemRoles.ProjectManager, engDept.Id, "EMP-002", "Senior Project Manager");

        await SeedUserAsync(context, passwordHasher, "employee@worksphere.local", "Emp@1234", "Software Engineer",
            SystemRoles.Employee, engDept.Id, "EMP-003", "Backend Developer");

        // Additional sample employees
        if (!await context.Employees.AnyAsync(e => e.EmployeeCode == "EMP-004"))
        {
            context.Employees.AddRange(
                new Employee
                {
                    DepartmentId = hrDept.Id,
                    EmployeeCode = "EMP-004",
                    FullName = "Nguyen Minh Anh",
                    Email = "minhanh@worksphere.local",
                    PhoneNumber = "0901234567",
                    JobTitle = "HR Business Partner",
                    HireDate = DateTime.UtcNow.AddMonths(-14).Date,
                    Status = EmploymentStatus.Active,
                    CreatedBy = "System"
                },
                new Employee
                {
                    DepartmentId = opsDept.Id,
                    EmployeeCode = "EMP-005",
                    FullName = "Tran Quoc Bao",
                    Email = "quocbao@worksphere.local",
                    PhoneNumber = "0907654321",
                    JobTitle = "DevOps Engineer",
                    HireDate = DateTime.UtcNow.AddMonths(-8).Date,
                    Status = EmploymentStatus.Active,
                    CreatedBy = "System"
                }
            );
            await context.SaveChangesAsync();
        }

        // 5. Seed Teams
        if (!await context.Teams.AnyAsync())
        {
            var backendTeam = new Team
            {
                Name = "Backend Core",
                DepartmentId = engDept.Id,
                Description = "ASP.NET Core API & Database Engineering",
                CreatedBy = "System"
            };
            var opsTeam = new Team
            {
                Name = "Cloud & DevOps",
                DepartmentId = opsDept.Id,
                Description = "CI/CD, Docker, PostgreSQL & Cloud Infrastructure",
                CreatedBy = "System"
            };
            context.Teams.AddRange(backendTeam, opsTeam);
            await context.SaveChangesAsync();
        }

        // 6. Seed Sample Projects, Tasks, Subtasks, Comments & Notifications
        if (!await context.Projects.AnyAsync())
        {
            var adminUser = await context.Users.FirstAsync(u => u.NormalizedEmail == "ADMIN@WORKSPHERE.LOCAL");
            var pmUser = await context.Users.FirstAsync(u => u.NormalizedEmail == "PM@WORKSPHERE.LOCAL");
            var empUser = await context.Users.FirstAsync(u => u.NormalizedEmail == "EMPLOYEE@WORKSPHERE.LOCAL");

            var proj1 = new Project
            {
                Name = "WorkSphere Platform v2",
                Code = "WS-CORE",
                Description = "Next-gen enterprise workforce & task management platform with .NET 10 and React.",
                StartDate = DateTime.UtcNow.AddDays(-20),
                EndDate = DateTime.UtcNow.AddDays(40),
                Budget = 45000,
                Priority = ProjectPriority.High,
                Status = ProjectStatus.Active,
                CreatedBy = pmUser.Email
            };

            var proj2 = new Project
            {
                Name = "Cloud Infrastructure Migration",
                Code = "CLOUD-MIG",
                Description = "Migrate database workloads to PostgreSQL and containerize microservices.",
                StartDate = DateTime.UtcNow.AddDays(-10),
                EndDate = DateTime.UtcNow.AddDays(25),
                Budget = 80000,
                Priority = ProjectPriority.Critical,
                Status = ProjectStatus.Active,
                CreatedBy = adminUser.Email
            };

            var proj3 = new Project
            {
                Name = "Mobile Companion App",
                Code = "WS-MOB",
                Description = "Cross-platform mobile app for task approvals and push notifications.",
                StartDate = DateTime.UtcNow.AddDays(5),
                EndDate = DateTime.UtcNow.AddDays(65),
                Budget = 30000,
                Priority = ProjectPriority.Medium,
                Status = ProjectStatus.Planning,
                CreatedBy = pmUser.Email
            };

            context.Projects.AddRange(proj1, proj2, proj3);
            await context.SaveChangesAsync();

            context.ProjectMembers.AddRange(
                new ProjectMember { ProjectId = proj1.Id, UserId = pmUser.Id, Role = ProjectMemberRole.ProjectManager },
                new ProjectMember { ProjectId = proj1.Id, UserId = empUser.Id, Role = ProjectMemberRole.Member },
                new ProjectMember { ProjectId = proj1.Id, UserId = adminUser.Id, Role = ProjectMemberRole.Viewer },
                new ProjectMember { ProjectId = proj2.Id, UserId = adminUser.Id, Role = ProjectMemberRole.ProjectManager },
                new ProjectMember { ProjectId = proj2.Id, UserId = pmUser.Id, Role = ProjectMemberRole.TeamLeader },
                new ProjectMember { ProjectId = proj2.Id, UserId = empUser.Id, Role = ProjectMemberRole.Member },
                new ProjectMember { ProjectId = proj3.Id, UserId = pmUser.Id, Role = ProjectMemberRole.ProjectManager }
            );

            var t1 = new WorkTask
            {
                ProjectId = proj1.Id,
                Title = "Implement JWT Refresh Token Rotation",
                Description = "Add SHA-256 token hashing and reuse detection across devices.",
                Status = WorkTaskStatus.Done,
                Priority = TaskPriority.High,
                EstimatedHours = 8,
                ActualHours = 7.5m,
                DueDate = DateTime.UtcNow.AddDays(-5),
                CompletedAt = DateTime.UtcNow.AddDays(-6),
                CreatedBy = pmUser.Email
            };

            var t2 = new WorkTask
            {
                ProjectId = proj1.Id,
                Title = "Build Kanban Board & Subtask Checklist",
                Description = "Interactive 4-column Kanban board with workflow validation.",
                Status = WorkTaskStatus.InProgress,
                Priority = TaskPriority.High,
                EstimatedHours = 12,
                ActualHours = 6,
                DueDate = DateTime.UtcNow.AddDays(3),
                CreatedBy = pmUser.Email
            };

            var t3 = new WorkTask
            {
                ProjectId = proj1.Id,
                Title = "Configure Redis Dashboard Caching",
                Description = "Cache executive KPI summary with 2-minute TTL and fallback.",
                Status = WorkTaskStatus.InReview,
                Priority = TaskPriority.Medium,
                EstimatedHours = 6,
                ActualHours = 5,
                DueDate = DateTime.UtcNow.AddDays(-2), // Overdue for dashboard demo
                CreatedBy = pmUser.Email
            };

            var t4 = new WorkTask
            {
                ProjectId = proj2.Id,
                Title = "PostgreSQL Schema & Migration Setup",
                Description = "Configure Npgsql provider, indexes, and Hangfire PostgreSQL storage.",
                Status = WorkTaskStatus.Done,
                Priority = TaskPriority.Urgent,
                EstimatedHours = 10,
                ActualHours = 9,
                DueDate = DateTime.UtcNow.AddDays(-3),
                CompletedAt = DateTime.UtcNow.AddDays(-3),
                CreatedBy = adminUser.Email
            };

            var t5 = new WorkTask
            {
                ProjectId = proj2.Id,
                Title = "Setup Automated Hangfire Overdue Alerts",
                Description = "Hourly recurring job with idempotency key to prevent duplicate emails.",
                Status = WorkTaskStatus.ToDo,
                Priority = TaskPriority.Urgent,
                EstimatedHours = 8,
                ActualHours = 0,
                DueDate = DateTime.UtcNow.AddDays(-1), // Overdue for dashboard demo
                CreatedBy = adminUser.Email
            };

            var t6 = new WorkTask
            {
                ProjectId = proj3.Id,
                Title = "Define Mobile API Push Notification Contract",
                Description = "Design REST endpoints and payload schema for mobile push alerts.",
                Status = WorkTaskStatus.ToDo,
                Priority = TaskPriority.Low,
                EstimatedHours = 5,
                ActualHours = 0,
                DueDate = DateTime.UtcNow.AddDays(10),
                CreatedBy = pmUser.Email
            };

            context.Tasks.AddRange(t1, t2, t3, t4, t5, t6);
            await context.SaveChangesAsync();

            context.TaskAssignees.AddRange(
                new TaskAssignee { TaskId = t1.Id, UserId = empUser.Id, AssignedBy = pmUser.Email },
                new TaskAssignee { TaskId = t2.Id, UserId = empUser.Id, AssignedBy = pmUser.Email },
                new TaskAssignee { TaskId = t3.Id, UserId = empUser.Id, AssignedBy = pmUser.Email },
                new TaskAssignee { TaskId = t4.Id, UserId = adminUser.Id, AssignedBy = adminUser.Email },
                new TaskAssignee { TaskId = t5.Id, UserId = empUser.Id, AssignedBy = adminUser.Email },
                new TaskAssignee { TaskId = t6.Id, UserId = pmUser.Id, AssignedBy = pmUser.Email }
            );

            context.Subtasks.AddRange(
                new Subtask { TaskId = t2.Id, Title = "Design 4-column Kanban layout", IsCompleted = true, SortOrder = 1, CreatedBy = pmUser.Email },
                new Subtask { TaskId = t2.Id, Title = "Connect status transition API", IsCompleted = false, SortOrder = 2, CreatedBy = pmUser.Email },
                new Subtask { TaskId = t5.Id, Title = "Add idempotency key index", IsCompleted = true, SortOrder = 1, CreatedBy = adminUser.Email },
                new Subtask { TaskId = t5.Id, Title = "Configure SMTP credentials", IsCompleted = false, SortOrder = 2, CreatedBy = adminUser.Email }
            );

            context.TaskComments.AddRange(
                new TaskComment { TaskId = t2.Id, AuthorId = pmUser.Id, Content = "Please make sure incomplete subtasks block moving to Done.", CreatedBy = pmUser.Email },
                new TaskComment { TaskId = t2.Id, AuthorId = empUser.Id, Content = "Implemented and covered with unit & integration tests!", CreatedBy = empUser.Email }
            );

            context.TimeEntries.AddRange(
                new TimeEntry { TaskId = t1.Id, UserId = empUser.Id, Hours = 7.5m, WorkDate = DateTime.UtcNow.AddDays(-6), Description = "Auth & refresh rotation implementation" },
                new TimeEntry { TaskId = t2.Id, UserId = empUser.Id, Hours = 6m, WorkDate = DateTime.UtcNow.AddDays(-1), Description = "Kanban UI and modal state" }
            );

            context.Notifications.AddRange(
                new Notification
                {
                    UserId = adminUser.Id,
                    Title = "Welcome to WorkSphere",
                    Message = "Sample projects, employees, and tasks have been seeded for your workspace.",
                    Type = NotificationType.System,
                    IdempotencyKey = $"seed-welcome-{adminUser.Id}"
                },
                new Notification
                {
                    UserId = empUser.Id,
                    Title = "New Task Assigned",
                    Message = "You have been assigned to 'Build Kanban Board & Subtask Checklist'.",
                    Type = NotificationType.TaskAssigned,
                    ReferenceId = t2.Id,
                    ReferenceType = nameof(WorkTask),
                    IdempotencyKey = $"seed-assign-{t2.Id}-{empUser.Id}"
                }
            );

            await context.SaveChangesAsync();
        }

        // 7. Seed System Settings
        if (!await context.SystemSettings.AnyAsync())
        {
            context.SystemSettings.AddRange(
                new SystemSetting { Key = "TaskDueSoonHours", Value = "24", Description = "Hours before due date to send reminder", UpdatedBy = "System" },
                new SystemSetting { Key = "MaxFailedLoginAttempts", Value = "5", Description = "Failed login attempts before lockout", UpdatedBy = "System" },
                new SystemSetting { Key = "EnableEmailNotifications", Value = "true", Description = "Global switch for outgoing email notifications", UpdatedBy = "System" }
            );
            await context.SaveChangesAsync();
        }
    }

    private static async Task SeedUserAsync(
        WorkSphereDbContext context,
        IPasswordHashService passwordHasher,
        string email,
        string password,
        string fullName,
        string roleName,
        Guid departmentId,
        string empCode,
        string jobTitle)
    {
        var normalizedEmail = email.ToUpperInvariant();
        if (await context.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail))
            return;

        var user = new User
        {
            Email = email,
            NormalizedEmail = normalizedEmail,
            FullName = fullName,
            IsActive = true,
            CreatedBy = "System"
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);
        context.Users.Add(user);

        var role = await context.Roles.FirstAsync(r => r.NormalizedName == roleName.ToUpperInvariant());
        context.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id, AssignedBy = "System" });
        context.NotificationPreferences.Add(new NotificationPreference { UserId = user.Id });

        if (!await context.Employees.AnyAsync(e => e.EmployeeCode == empCode))
        {
            context.Employees.Add(new Employee
            {
                UserId = user.Id,
                DepartmentId = departmentId,
                EmployeeCode = empCode,
                FullName = fullName,
                Email = email,
                JobTitle = jobTitle,
                HireDate = DateTime.UtcNow.Date,
                Status = EmploymentStatus.Active,
                CreatedBy = "System"
            });
        }

        await context.SaveChangesAsync();
    }
}
