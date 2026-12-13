using ArchBudget.Application.Execution;
using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArchBudget.Infrastructure.Persistence.Repositories;

internal sealed class ActualExpenseRepository(ArchBudgetDbContext dbContext) : IActualExpenseRepository
{
    public async Task<IReadOnlyList<ActualExecutionExpense>> GetExpensesAsync(
        Guid projectId,
        Guid? versionId,
        Guid? itemId,
        CancellationToken cancellationToken)
    {
        var query = dbContext.ActualExecutionExpenses
            .AsNoTracking()
            .Where(x => x.ProjectId == projectId);

        if (versionId.HasValue)
        {
            query = query.Where(x => x.BudgetVersionId == versionId.Value);
        }

        if (itemId.HasValue)
        {
            query = query.Where(x => x.ProjectItemId == itemId.Value);
        }

        var list = await query
            .OrderByDescending(x => x.PaymentDate)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return list
            .OrderByDescending(x => x.PaymentDate)
            .ThenByDescending(x => x.CreatedAtUtc)
            .ToList();
    }

    public Task<ActualExecutionExpense?> GetByIdAsync(
        Guid projectId,
        Guid expenseId,
        CancellationToken cancellationToken) =>
        dbContext.ActualExecutionExpenses
            .SingleOrDefaultAsync(x => x.ProjectId == projectId && x.Id == expenseId, cancellationToken);

    public async Task AddAsync(ActualExecutionExpense expense, CancellationToken cancellationToken) =>
        await dbContext.ActualExecutionExpenses.AddAsync(expense, cancellationToken).ConfigureAwait(false);

    public void Remove(ActualExecutionExpense expense) =>
        dbContext.ActualExecutionExpenses.Remove(expense);

    public async Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken) =>
        await dbContext.AuditLogs.AddAsync(auditLog, cancellationToken).ConfigureAwait(false);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
