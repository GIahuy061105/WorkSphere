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

        // 4. Seed Default Users & Employees
        await SeedUserAsync(context, passwordHasher, "admin@worksphere.local", "Admin@123", "System Administrator",
            SystemRoles.SuperAdmin, engDept.Id, "EMP-001", "Platform Administrator");

        await SeedUserAsync(context, passwordHasher, "pm@worksphere.local", "Pm@12345", "Project Manager",
            SystemRoles.ProjectManager, engDept.Id, "EMP-002", "Senior Project Manager");

        await SeedUserAsync(context, passwordHasher, "employee@worksphere.local", "Emp@1234", "Software Engineer",
            SystemRoles.Employee, engDept.Id, "EMP-003", "Backend Developer");

        // 5. Seed System Settings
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
