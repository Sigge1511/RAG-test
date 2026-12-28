using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RAG_SSC.Infrastructure.Data;

namespace RAG_SSC.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString) =>
        services.AddDbContext<KnowledgeDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql => npgsql.UseVector()));

    /// <summary>Applies pending migrations and optionally adds the test data.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, bool seed)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<KnowledgeDbContext>();
        await db.Database.MigrateAsync();

        if (seed)
        {
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<KnowledgeDbContext>>();
            await DatabaseSeeder.SeedAsync(db, logger);
        }
    }
}
