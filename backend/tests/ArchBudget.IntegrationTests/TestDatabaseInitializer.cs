using ArchBudget.Infrastructure.Persistence;
using ArchBudget.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace ArchBudget.IntegrationTests;

internal static class TestDatabaseInitializer
{
    public static async Task ResetAndSeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ArchBudgetDbContext>();

        if (dbContext.Database.IsNpgsql())
        {
            await dbContext.Database.ExecuteSqlRawAsync(
                "DROP SCHEMA IF EXISTS public CASCADE; CREATE SCHEMA public;")
                .ConfigureAwait(false);
            await dbContext.Database.MigrateAsync().ConfigureAwait(false);
        }
        else
        {
            await dbContext.Database.EnsureCreatedAsync().ConfigureAwait(false);
        }

        var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
        await seeder.SeedAsync(CancellationToken.None).ConfigureAwait(false);
    }
}
