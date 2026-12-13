using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Admin;

public interface IAdminRepository
{
    Task<IReadOnlyList<Tenant>> GetTenantsAsync(CancellationToken cancellationToken);
    Task<Tenant?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<bool> TenantCodeExistsAsync(string normalizedCode, CancellationToken cancellationToken);
    Task AddTenantAsync(Tenant tenant, CancellationToken cancellationToken);

    Task<IReadOnlyList<User>> GetUsersAsync(CancellationToken cancellationToken);
    Task<User?> GetUserByIdAsync(Guid userId, CancellationToken cancellationToken);
    Task<bool> UserEmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken);
    Task AddUserAsync(User user, CancellationToken cancellationToken);
    Task RevokeActiveRefreshTokensForUserAsync(Guid userId, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken);

    Task<IReadOnlyList<AuditLog>> GetAuditLogsAsync(AuditLogFilter filter, CancellationToken cancellationToken);
    Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
