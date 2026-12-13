using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Execution;

public interface IActualExpenseRepository
{
    Task<IReadOnlyList<ActualExecutionExpense>> GetExpensesAsync(
        Guid projectId,
        Guid? versionId,
        Guid? itemId,
        CancellationToken cancellationToken);

    Task<ActualExecutionExpense?> GetByIdAsync(
        Guid projectId,
        Guid expenseId,
        CancellationToken cancellationToken);

    Task AddAsync(ActualExecutionExpense expense, CancellationToken cancellationToken);
    void Remove(ActualExecutionExpense expense);
    Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
