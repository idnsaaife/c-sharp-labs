using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace SkipMaster.Persistence;

public static class PersistenceExtensions
{
    public static IServiceCollection AddSkipMasterPersistence(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddDbContextFactory<SkipMasterDbContext>(options => options.UseNpgsql(connectionString));
        services.AddSingleton<SemesterSessionManager>();
        services.AddSingleton<HistoryRepository>();
        return services;
    }
}
