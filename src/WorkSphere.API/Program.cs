using Hangfire;
using Microsoft.EntityFrameworkCore;
using Serilog;
using WorkSphere.API.Extensions;
using WorkSphere.API.Middleware;
using WorkSphere.Application;
using WorkSphere.Application.Common.Interfaces;
using WorkSphere.Infrastructure;
using WorkSphere.Infrastructure.BackgroundJobs;
using WorkSphere.Infrastructure.Persistence;
using WorkSphere.Infrastructure.Persistence.Seed;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, configuration) =>
    configuration.ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console());

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddControllers();
builder.Services.AddCors(options =>
{
    options.AddPolicy("WorkSphereCors", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
        if (origins is null || origins.Length == 0)
        {
            var rawOrigins = builder.Configuration["Cors:AllowedOrigins"];
            origins = !string.IsNullOrWhiteSpace(rawOrigins)
                ? rawOrigins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : new[] { "http://localhost:5173", "http://localhost:3000", "http://localhost:8080", "https://work-sphere-ashen.vercel.app" };
        }

        policy.WithOrigins(origins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddSwaggerWithJwt();
builder.Services.AddAuthRateLimiting();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseMiddleware<GlobalExceptionHandlerMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "WorkSphere API v1"));
}

app.UseSerilogRequestLogging();
app.UseCors("WorkSphereCors");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

var hangfireEnabled = builder.Configuration.GetValue<bool>("Hangfire:Enabled");
if (hangfireEnabled)
{
    app.UseHangfireDashboard("/hangfire");
    RecurringJob.AddOrUpdate<OverdueTaskNotificationJob>(
        "overdue-task-notifications",
        job => job.ExecuteAsync(CancellationToken.None),
        Cron.Hourly);
}

// Auto-migrate & seed on startup if configured (skipped in InMemory/Test unless explicitly triggered)
var autoMigrate = builder.Configuration.GetValue<bool>("Database:AutoMigrate", true);
if (autoMigrate)
{
    using var scope = app.Services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<WorkSphereDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHashService>();

    if (context.Database.IsNpgsql())
    {
        await context.Database.MigrateAsync();
    }
    else
    {
        await context.Database.EnsureCreatedAsync();
    }

    await DbInitializer.SeedAsync(context, hasher);
}

app.Run();

public partial class Program { }
