using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ArchBudget.Infrastructure.Persistence;

public sealed class ArchBudgetDbContextFactory : IDesignTimeDbContextFactory<ArchBudgetDbContext>
{
    public ArchBudgetDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=archbudget;Username=archbudget;Password=archbudget_dev";

        var optionsBuilder = new DbContextOptionsBuilder<ArchBudgetDbContext>();
        optionsBuilder.UseNpgsql(connectionString);

        return new ArchBudgetDbContext(optionsBuilder.Options, AnonymousTenantContext.Instance);
    }
}
