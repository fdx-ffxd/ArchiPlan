using ArchBudget.Application.Admin;
using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArchBudget.Infrastructure.Persistence.Repositories;

public sealed class AdminRepository(ArchBudgetDbContext dbContext) : IAdminRepository
{
    public async Task<IReadOnlyList<Tenant>> GetTenantsAsync(CancellationToken cancellationToken) =>
        await dbContext.Tenants
            .OrderBy(x => x.Code)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<Tenant?> GetTenantByIdAsync(Guid tenantId, CancellationToken cancellationToken) =>
        dbContext.Tenants.SingleOrDefaultAsync(x => x.Id == tenantId, cancellationToken);

    public Task<bool> TenantCodeExistsAsync(string normalizedCode, CancellationToken cancellationToken) =>
        dbContext.Tenants.AnyAsync(x => x.Code == normalizedCode, cancellationToken);

    public async Task AddTenantAsync(Tenant tenant, CancellationToken cancellationToken) =>
        await dbContext.Tenants.AddAsync(tenant, cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyList<User>> GetUsersAsync(CancellationToken cancellationToken) =>
        await dbContext.Users
            .Include(x => x.Tenant)
            .OrderBy(x => x.Email)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<User?> GetUserByIdAsync(Guid userId, CancellationToken cancellationToken) =>
        dbContext.Users
            .Include(x => x.Tenant)
            .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);

    public Task<bool> UserEmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        dbContext.Users
            .IgnoreQueryFilters()
            .AnyAsync(x => x.Email == normalizedEmail, cancellationToken);

    public async Task AddUserAsync(User user, CancellationToken cancellationToken) =>
        await dbContext.Users.AddAsync(user, cancellationToken).ConfigureAwait(false);

    public async Task RevokeActiveRefreshTokensForUserAsync(
        Guid userId,
        DateTimeOffset revokedAtUtc,
        CancellationToken cancellationToken)
    {
        var activeTokens = await dbContext.RefreshTokens
            .Where(x => x.UserId == userId && x.RevokedAtUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var token in activeTokens)
        {
            token.Revoke(revokedAtUtc);
        }
    }

    public async Task<IReadOnlyList<AuditLog>> GetAuditLogsAsync(
        AuditLogFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);

        IQueryable<AuditLog> query = dbContext.AuditLogs;

        if (filter.UserId.HasValue)
        {
            query = query.Where(x => x.UserId == filter.UserId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.UserEmail))
        {
            var normalizedEmail = filter.UserEmail.Trim().ToLowerInvariant();
            query = query.Where(x => x.UserEmail != null && x.UserEmail.Contains(normalizedEmail));
        }

        var items = await query.ToListAsync(cancellationToken).ConfigureAwait(false);

        IEnumerable<AuditLog> filtered = items;
        if (filter.FromUtc.HasValue)
        {
            filtered = filtered.Where(x => x.OccurredAtUtc >= filter.FromUtc.Value);
        }

        if (filter.ToUtc.HasValue)
        {
            filtered = filtered.Where(x => x.OccurredAtUtc <= filter.ToUtc.Value);
        }

        return filtered
            .OrderByDescending(x => x.OccurredAtUtc)
            .Take(filter.Limit)
            .ToList();
    }

    public async Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken) =>
        await dbContext.AuditLogs.AddAsync(auditLog, cancellationToken).ConfigureAwait(false);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
