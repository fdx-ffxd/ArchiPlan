using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Projects;

public interface IStudioProfileRepository
{
    Task<StudioProfile?> GetByTenantIdAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<Tenant?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken);
    Task AddAsync(StudioProfile profile, CancellationToken cancellationToken);
    Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IStudioLogoStorage
{
    Task<string> SaveLogoAsync(
        Guid tenantId,
        string fileName,
        string contentType,
        byte[] content,
        CancellationToken cancellationToken);

    Task<byte[]?> ReadLogoAsync(string storagePath, CancellationToken cancellationToken);
    Task DeleteLogoAsync(string storagePath, CancellationToken cancellationToken);
}
