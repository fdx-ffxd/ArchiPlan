using ArchBudget.Application.Certificates;
using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArchBudget.Infrastructure.Persistence.Repositories;

internal sealed class CertificateRepository(ArchBudgetDbContext dbContext) : ICertificateRepository
{
    public async Task<IReadOnlyList<WorkCertificate>> GetByProjectWithLinesAsync(
        Guid projectId,
        CancellationToken cancellationToken) =>
        await dbContext.WorkCertificates
            .Include(c => c.Lines)
            .Where(c => c.ProjectId == projectId)
            .OrderByDescending(c => c.SequenceNumber)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<WorkCertificate?> GetByIdWithLinesAsync(
        Guid projectId,
        Guid certificateId,
        CancellationToken cancellationToken) =>
        dbContext.WorkCertificates
            .Include(c => c.Lines)
            .SingleOrDefaultAsync(c => c.ProjectId == projectId && c.Id == certificateId, cancellationToken);

    public async Task<int> GetNextSequenceNumberAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var max = await dbContext.WorkCertificates
            .Where(c => c.ProjectId == projectId)
            .Select(c => (int?)c.SequenceNumber)
            .MaxAsync(cancellationToken)
            .ConfigureAwait(false);

        return (max ?? 0) + 1;
    }

    public async Task AddCertificateAsync(WorkCertificate certificate, CancellationToken cancellationToken) =>
        await dbContext.WorkCertificates.AddAsync(certificate, cancellationToken).ConfigureAwait(false);

    public async Task AddLinesAsync(IEnumerable<WorkCertificateLine> lines, CancellationToken cancellationToken) =>
        await dbContext.WorkCertificateLines.AddRangeAsync(lines, cancellationToken).ConfigureAwait(false);

    public void RemoveLines(IEnumerable<WorkCertificateLine> lines) =>
        dbContext.WorkCertificateLines.RemoveRange(lines);

    public async Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken) =>
        await dbContext.AuditLogs.AddAsync(auditLog, cancellationToken).ConfigureAwait(false);

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (dbContext.Database.CurrentTransaction is not null)
        {
            await action(cancellationToken).ConfigureAwait(false);
            return;
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);
        try
        {
            await action(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
