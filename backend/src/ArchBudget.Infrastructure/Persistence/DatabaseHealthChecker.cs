using System.Data.Common;
using ArchBudget.Application.Health;

namespace ArchBudget.Infrastructure.Persistence;

public sealed class DatabaseHealthChecker(ArchBudgetDbContext dbContext) : IDatabaseHealthChecker
{
    public async Task<bool> CanConnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await dbContext.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
