using ArchBudget.Application.Catalog;
using ArchBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ArchBudget.Infrastructure.Persistence.Repositories;

public sealed class CatalogRepository(ArchBudgetDbContext dbContext) : ICatalogRepository
{
    public async Task<IReadOnlyList<CatalogTemplate>> GetTemplatesAsync(
        Guid? scopeTenantId,
        bool includeGlobal,
        CancellationToken cancellationToken)
    {
        IQueryable<CatalogTemplate> query = dbContext.CatalogTemplates
            .Include(t => t.Chapters)
            .ThenInclude(c => c.SubChapters)
            .ThenInclude(s => s.Items);

        query = ApplyScopeFilter(query, scopeTenantId, includeGlobal);
        return await query.ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CatalogTemplate>> GetTemplatesWithTreesAsync(
        Guid? scopeTenantId,
        bool includeGlobal,
        string? templateCode,
        CancellationToken cancellationToken)
    {
        IQueryable<CatalogTemplate> query = dbContext.CatalogTemplates
            .AsNoTracking()
            .Include(t => t.Chapters)
            .ThenInclude(c => c.SubChapters)
            .ThenInclude(s => s.Items)
            .ThenInclude(i => i.ItemResources)
            .ThenInclude(ir => ir.CatalogResource);

        query = ApplyScopeFilter(query, scopeTenantId, includeGlobal);
        if (!string.IsNullOrWhiteSpace(templateCode))
        {
            var normalized = templateCode.Trim().ToUpperInvariant();
            query = query.Where(t => t.Code == normalized);
        }

        return await query.ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<CatalogTemplate?> GetTemplateWithTreeAsync(Guid templateId, CancellationToken cancellationToken) =>
        dbContext.CatalogTemplates
            .Include(t => t.Chapters)
            .ThenInclude(c => c.SubChapters)
            .ThenInclude(s => s.Items)
            .ThenInclude(i => i.ItemResources)
            .ThenInclude(ir => ir.CatalogResource)
            .SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);

    public Task<CatalogTemplate?> GetTemplateByCodeInScopeAsync(
        string code,
        Guid? tenantId,
        CancellationToken cancellationToken) =>
        dbContext.CatalogTemplates
            .SingleOrDefaultAsync(t => t.Code == code && t.TenantId == tenantId, cancellationToken);

    public async Task AddTemplateAsync(CatalogTemplate catalogTemplate, CancellationToken cancellationToken) =>
        await dbContext.CatalogTemplates.AddAsync(catalogTemplate, cancellationToken).ConfigureAwait(false);

    public Task<CatalogChapter?> GetChapterByIdAsync(Guid chapterId, CancellationToken cancellationToken) =>
        dbContext.CatalogChapters.SingleOrDefaultAsync(c => c.Id == chapterId, cancellationToken);

    public async Task<IReadOnlyList<string>> GetChapterCodesByTemplateAsync(
        Guid templateId,
        CancellationToken cancellationToken) =>
        await dbContext.CatalogChapters
            .Where(c => c.TemplateId == templateId)
            .Select(c => c.Code)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task AddChapterAsync(CatalogChapter chapter, CancellationToken cancellationToken) =>
        await dbContext.CatalogChapters.AddAsync(chapter, cancellationToken).ConfigureAwait(false);

    public Task<CatalogSubChapter?> GetSubChapterByIdAsync(Guid subChapterId, CancellationToken cancellationToken) =>
        dbContext.CatalogSubChapters.SingleOrDefaultAsync(s => s.Id == subChapterId, cancellationToken);

    public async Task<IReadOnlyList<string>> GetSubChapterCodesByChapterAsync(
        Guid chapterId,
        CancellationToken cancellationToken) =>
        await dbContext.CatalogSubChapters
            .Where(s => s.ChapterId == chapterId)
            .Select(s => s.Code)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task AddSubChapterAsync(CatalogSubChapter subChapter, CancellationToken cancellationToken) =>
        await dbContext.CatalogSubChapters.AddAsync(subChapter, cancellationToken).ConfigureAwait(false);

    public Task<CatalogItem?> GetItemByIdAsync(Guid itemId, CancellationToken cancellationToken) =>
        dbContext.CatalogItems
            .Include(i => i.ItemResources)
            .ThenInclude(ir => ir.CatalogResource)
            .SingleOrDefaultAsync(i => i.Id == itemId, cancellationToken);

    public async Task<IReadOnlyList<CatalogItem>> FindItemsByCodeInScopeAsync(
        string itemCode,
        string? templateCode,
        Guid? tenantId,
        CancellationToken cancellationToken)
    {
        var normalizedItemCode = itemCode.Trim().ToUpperInvariant();
        IQueryable<CatalogItem> query = dbContext.CatalogItems
            .Include(i => i.SubChapter)
            .ThenInclude(s => s!.Chapter)
            .ThenInclude(c => c!.Template)
            .Where(i => i.TenantId == tenantId && i.Code == normalizedItemCode);

        if (!string.IsNullOrWhiteSpace(templateCode))
        {
            var normalizedTemplate = templateCode.Trim().ToUpperInvariant();
            query = query.Where(i =>
                i.SubChapter != null
                && i.SubChapter.Chapter != null
                && i.SubChapter.Chapter.Template != null
                && i.SubChapter.Chapter.Template.Code == normalizedTemplate);
        }

        return await query.ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<string>> GetItemCodesBySubChapterAsync(
        Guid subChapterId,
        CancellationToken cancellationToken) =>
        await dbContext.CatalogItems
            .Where(i => i.SubChapterId == subChapterId)
            .Select(i => i.Code)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task AddItemAsync(CatalogItem item, CancellationToken cancellationToken) =>
        await dbContext.CatalogItems.AddAsync(item, cancellationToken).ConfigureAwait(false);

    public Task<CatalogItemResource?> GetItemResourceAsync(
        Guid itemId,
        Guid resourceId,
        CancellationToken cancellationToken) =>
        dbContext.CatalogItemResources
            .SingleOrDefaultAsync(
                ir => ir.CatalogItemId == itemId && ir.CatalogResourceId == resourceId,
                cancellationToken);

    public Task<CatalogItemResource?> GetItemResourceByIdAsync(
        Guid itemResourceId,
        CancellationToken cancellationToken) =>
        dbContext.CatalogItemResources
            .SingleOrDefaultAsync(ir => ir.Id == itemResourceId, cancellationToken);

    public async Task AddItemResourceAsync(CatalogItemResource itemResource, CancellationToken cancellationToken) =>
        await dbContext.CatalogItemResources.AddAsync(itemResource, cancellationToken).ConfigureAwait(false);

    public void RemoveItemResource(CatalogItemResource itemResource) =>
        dbContext.CatalogItemResources.Remove(itemResource);

    public async Task<IReadOnlyList<CatalogResource>> GetResourcesAsync(
        Guid? scopeTenantId,
        bool includeGlobal,
        ResourceType? typeFilter,
        string? search,
        CancellationToken cancellationToken)
    {
        IQueryable<CatalogResource> query = dbContext.CatalogResources;
        query = ApplyScopeFilter(query, scopeTenantId, includeGlobal);

        if (typeFilter.HasValue)
        {
            query = query.Where(r => r.Type == typeFilter.Value);
        }

        var items = await query.ToListAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(search))
        {
            return items;
        }

        var term = search.Trim();
        return items
            .Where(r => r.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public Task<CatalogResource?> GetResourceByIdAsync(Guid resourceId, CancellationToken cancellationToken) =>
        dbContext.CatalogResources.SingleOrDefaultAsync(r => r.Id == resourceId, cancellationToken);

    public Task<CatalogResource?> GetResourceByCodeInScopeAsync(
        string code,
        Guid? tenantId,
        CancellationToken cancellationToken) =>
        dbContext.CatalogResources
            .SingleOrDefaultAsync(r => r.Code == code && r.TenantId == tenantId, cancellationToken);

    public async Task<IReadOnlyList<string>> GetResourceCodesInScopeAsync(
        Guid? tenantId,
        CancellationToken cancellationToken) =>
        await dbContext.CatalogResources
            .Where(r => r.TenantId == tenantId)
            .Select(r => r.Code)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task AddResourceAsync(CatalogResource resource, CancellationToken cancellationToken) =>
        await dbContext.CatalogResources.AddAsync(resource, cancellationToken).ConfigureAwait(false);

    public async Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken) =>
        await dbContext.AuditLogs.AddAsync(auditLog, cancellationToken).ConfigureAwait(false);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);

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

    private static IQueryable<T> ApplyScopeFilter<T>(
        IQueryable<T> query,
        Guid? scopeTenantId,
        bool includeGlobal)
        where T : class, Domain.Common.IGlobalOrTenantEntity
    {
        if (includeGlobal && scopeTenantId.HasValue)
        {
            return query.Where(x => x.TenantId == null || x.TenantId == scopeTenantId.Value);
        }

        if (includeGlobal)
        {
            return query.Where(x => x.TenantId == null);
        }

        return scopeTenantId.HasValue
            ? query.Where(x => x.TenantId == scopeTenantId.Value)
            : query.Where(x => false);
    }
}
