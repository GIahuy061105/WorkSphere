using Hangfire;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WorkSphere.Application.Common.Interfaces;
using WorkSphere.Domain.Interfaces;
using WorkSphere.Infrastructure.Audit;
using WorkSphere.Infrastructure.BackgroundJobs;
using WorkSphere.Infrastructure.Caching;
using WorkSphere.Infrastructure.Email;
using WorkSphere.Infrastructure.Identity;
using WorkSphere.Infrastructure.Persistence;
using WorkSphere.Infrastructure.Persistence.Repositories;

namespace WorkSphere.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.Configure<SmtpSettings>(configuration.GetSection(SmtpSettings.SectionName));

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        var useInMemory = configuration.GetValue<bool>("UseInMemoryDatabase");

        if (!useInMemory && !string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddDbContext<WorkSphereDbContext>(options =>
                options.UseSqlServer(connectionString, sql =>
                {
                    sql.MigrationsAssembly(typeof(WorkSphereDbContext).Assembly.FullName);
                    sql.EnableRetryOnFailure(3);
                }));
        }

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<WorkSphereDbContext>());
        services.AddScoped(typeof(IRepository<>), typeof(GenericRepository<>));
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IPasswordHashService, PasswordHashService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IEmailService, SmtpEmailService>();

        // Redis Cache (or fallback to DistributedMemoryCache if Redis connection string not set)
        var redisConnection = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConnection))
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnection;
                options.InstanceName = "WorkSphere_";
            });
        }
        else
        {
            services.AddDistributedMemoryCache();
        }
        services.AddScoped<ICacheService, CacheService>();

        // Permission-Based Authorization
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

        // Hangfire (enabled when SQL Server connection is present and Hangfire:Enabled is true)
        var hangfireEnabled = configuration.GetValue<bool>("Hangfire:Enabled");
        if (hangfireEnabled && !string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddHangfire(config => config
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseSqlServerStorage(connectionString));
            services.AddHangfireServer();
        }

        services.AddScoped<OverdueTaskNotificationJob>();

        return services;
    }
}
