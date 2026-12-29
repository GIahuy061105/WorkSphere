using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using WorkSphere.Application.Features.Administration;
using WorkSphere.Application.Features.Auth;
using WorkSphere.Application.Features.Employees;
using WorkSphere.Application.Features.Notifications;
using WorkSphere.Application.Features.Projects;
using WorkSphere.Application.Features.Reports;
using WorkSphere.Application.Features.Roles;
using WorkSphere.Application.Features.Tasks;

namespace WorkSphere.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IEmployeeService, EmployeeService>();
        services.AddScoped<IProjectService, ProjectService>();
        services.AddScoped<ITaskService, TaskService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IAdminService, AdminService>();

        return services;
    }
}
