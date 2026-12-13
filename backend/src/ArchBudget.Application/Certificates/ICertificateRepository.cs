using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Certificates;

public interface ICertificateRepository
{
    Task<IReadOnlyList<WorkCertificate>> GetByProjectWithLinesAsync(Guid projectId, CancellationToken cancellationToken);
    Task<WorkCertificate?> GetByIdWithLinesAsync(Guid projectId, Guid certificateId, CancellationToken cancellationToken);
    Task<int> GetNextSequenceNumberAsync(Guid projectId, CancellationToken cancellationToken);
    Task AddCertificateAsync(WorkCertificate certificate, CancellationToken cancellationToken);
    Task AddLinesAsync(IEnumerable<WorkCertificateLine> lines, CancellationToken cancellationToken);
    void RemoveLines(IEnumerable<WorkCertificateLine> lines);
    Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
