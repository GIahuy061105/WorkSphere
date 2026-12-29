using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace WorkSphere.Infrastructure.Persistence;

public class WorkSphereDbContextFactory : IDesignTimeDbContextFactory<WorkSphereDbContext>
{
    public WorkSphereDbContext CreateDbContext(string[] args)
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        var optionsBuilder = new DbContextOptionsBuilder<WorkSphereDbContext>();
        optionsBuilder.UseNpgsql(
            "Host=localhost;Port=5432;Database=WorkSphereDb;Username=postgres;Password=postgres",
            npgsql => npgsql.MigrationsAssembly(typeof(WorkSphereDbContext).Assembly.FullName));

        return new WorkSphereDbContext(optionsBuilder.Options);
    }
}
