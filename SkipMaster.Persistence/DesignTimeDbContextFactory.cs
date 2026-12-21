using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SkipMaster.Persistence;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<SkipMasterDbContext>
{
    public SkipMasterDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("SKIPMASTER_CONNECTION_STRING")
            ?? "Host=127.0.0.1;Port=5433;Database=skipmaster;Username=skipmaster;Password=skipmaster";
        var options = new DbContextOptionsBuilder<SkipMasterDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new SkipMasterDbContext(options);
    }
}
