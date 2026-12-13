using ArchBudget.Application.Projects;
using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArchBudget.Infrastructure.Persistence.Repositories;

public sealed class StudioProfileRepository(ArchBudgetDbContext dbContext) : IStudioProfileRepository
{
    public Task<StudioProfile?> GetByTenantIdAsync(Guid tenantId, CancellationToken cancellationToken) =>
        dbContext.StudioProfiles.SingleOrDefaultAsync(x => x.TenantId == tenantId, cancellationToken);

    public Task<Tenant?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken) =>
        dbContext.Tenants.SingleOrDefaultAsync(x => x.Id == tenantId, cancellationToken);

    public async Task AddAsync(StudioProfile profile, CancellationToken cancellationToken) =>
        await dbContext.StudioProfiles.AddAsync(profile, cancellationToken).ConfigureAwait(false);

    public async Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken) =>
        await dbContext.AuditLogs.AddAsync(auditLog, cancellationToken).ConfigureAwait(false);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
