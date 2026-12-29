using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace WorkSphere.Infrastructure.Persistence;

public class WorkSphereDbContextFactory : IDesignTimeDbContextFactory<WorkSphereDbContext>
{
    public WorkSphereDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<WorkSphereDbContext>();
        optionsBuilder.UseSqlServer(
            "Server=localhost,1433;Database=WorkSphereDb;User Id=sa;Password=YourStrong@Password123;TrustServerCertificate=True;",
            sql => sql.MigrationsAssembly(typeof(WorkSphereDbContext).Assembly.FullName));

        return new WorkSphereDbContext(optionsBuilder.Options);
    }
}
