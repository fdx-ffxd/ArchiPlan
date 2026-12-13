using ArchBudget.Domain.Entities;

namespace ArchBudget.Application.Catalog;

public interface ICatalogRepository
{
    Task<IReadOnlyList<CatalogTemplate>> GetTemplatesAsync(Guid? scopeTenantId, bool includeGlobal, CancellationToken cancellationToken);
    Task<IReadOnlyList<CatalogTemplate>> GetTemplatesWithTreesAsync(
        Guid? scopeTenantId,
        bool includeGlobal,
        string? templateCode,
        CancellationToken cancellationToken);
    Task<CatalogTemplate?> GetTemplateWithTreeAsync(Guid templateId, CancellationToken cancellationToken);
    Task<CatalogTemplate?> GetTemplateByCodeInScopeAsync(string code, Guid? tenantId, CancellationToken cancellationToken);
    Task AddTemplateAsync(CatalogTemplate catalogTemplate, CancellationToken cancellationToken);

    Task<CatalogChapter?> GetChapterByIdAsync(Guid chapterId, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetChapterCodesByTemplateAsync(Guid templateId, CancellationToken cancellationToken);
    Task AddChapterAsync(CatalogChapter chapter, CancellationToken cancellationToken);

    Task<CatalogSubChapter?> GetSubChapterByIdAsync(Guid subChapterId, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetSubChapterCodesByChapterAsync(Guid chapterId, CancellationToken cancellationToken);
    Task AddSubChapterAsync(CatalogSubChapter subChapter, CancellationToken cancellationToken);

    Task<CatalogItem?> GetItemByIdAsync(Guid itemId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CatalogItem>> FindItemsByCodeInScopeAsync(
        string itemCode,
        string? templateCode,
        Guid? tenantId,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetItemCodesBySubChapterAsync(Guid subChapterId, CancellationToken cancellationToken);
    Task AddItemAsync(CatalogItem item, CancellationToken cancellationToken);

    Task<CatalogItemResource?> GetItemResourceAsync(Guid itemId, Guid resourceId, CancellationToken cancellationToken);
    Task<CatalogItemResource?> GetItemResourceByIdAsync(Guid itemResourceId, CancellationToken cancellationToken);
    Task AddItemResourceAsync(CatalogItemResource itemResource, CancellationToken cancellationToken);
    void RemoveItemResource(CatalogItemResource itemResource);

    Task<IReadOnlyList<CatalogResource>> GetResourcesAsync(
        Guid? scopeTenantId,
        bool includeGlobal,
        ResourceType? typeFilter,
        string? search,
        CancellationToken cancellationToken);
    Task<CatalogResource?> GetResourceByIdAsync(Guid resourceId, CancellationToken cancellationToken);
    Task<CatalogResource?> GetResourceByCodeInScopeAsync(string code, Guid? tenantId, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetResourceCodesInScopeAsync(Guid? tenantId, CancellationToken cancellationToken);
    Task AddResourceAsync(CatalogResource resource, CancellationToken cancellationToken);

    Task AddAuditLogAsync(AuditLog auditLog, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken);
}
