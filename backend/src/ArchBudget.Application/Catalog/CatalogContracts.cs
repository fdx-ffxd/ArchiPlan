namespace ArchBudget.Application.Catalog;

public sealed record CatalogTemplateSummaryDto(
    Guid Id,
    Guid? TenantId,
    string Scope,
    string Typology,
    string Code,
    string Name,
    string Description,
    bool IsSystemPreset,
    int ChapterCount,
    int ItemCount);

public sealed record CatalogResourceDto(
    Guid Id,
    Guid? TenantId,
    string Scope,
    string Code,
    string Type,
    string Name,
    string Unit,
    string CurrencyCode,
    decimal UnitPrice,
    DateOnly EffectiveDate,
    DateTimeOffset UpdatedAtUtc);

public sealed record CatalogItemResourceDto(
    Guid Id,
    Guid CatalogResourceId,
    string ResourceCode,
    string ResourceType,
    string ResourceName,
    string ResourceUnit,
    string CurrencyCode,
    decimal UnitPrice,
    decimal Yield,
    decimal WastePercentage,
    decimal DirectCost);

public sealed record CatalogItemDto(
    Guid Id,
    Guid SubChapterId,
    Guid? TenantId,
    string Code,
    string Name,
    string Unit,
    string TechnicalDescription,
    int SortOrder,
    IReadOnlyList<CatalogItemResourceDto> Resources,
    string? SourceReferenceCode = null,
    string LaborTrade = "ALBANILERIA",
    string CrewComposition = "",
    decimal StandardLaborHoursPerUnit = 0m,
    decimal LaborConditioningFactor = 1.000000m,
    decimal EffectiveLaborHoursPerUnit = 0m,
    string LaborConditioningNotes = "",
    string RequiredEquipmentNotes = "");

public sealed record CatalogSubChapterDto(
    Guid Id,
    Guid ChapterId,
    Guid? TenantId,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    IReadOnlyList<CatalogItemDto> Items);

public sealed record CatalogChapterDto(
    Guid Id,
    Guid TemplateId,
    Guid? TenantId,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    IReadOnlyList<CatalogSubChapterDto> SubChapters);

public sealed record CatalogTemplateTreeDto(
    Guid Id,
    Guid? TenantId,
    string Scope,
    string Typology,
    string Code,
    string Name,
    string Description,
    bool IsSystemPreset,
    IReadOnlyList<CatalogChapterDto> Chapters);

public sealed record CreateChapterRequest(
    Guid TemplateId,
    string? Code,
    string Name,
    string? Description,
    int SortOrder);

public sealed record UpdateChapterRequest(
    string Name,
    string? Description,
    int SortOrder);

public sealed record CreateSubChapterRequest(
    Guid ChapterId,
    string? Code,
    string Name,
    string? Description,
    int SortOrder);

public sealed record UpdateSubChapterRequest(
    string Name,
    string? Description,
    int SortOrder);

public sealed record CreateCatalogItemRequest(
    Guid SubChapterId,
    string? Code,
    string Name,
    string Unit,
    string TechnicalDescription,
    int SortOrder,
    string? SourceReferenceCode = null,
    string? LaborTrade = null,
    string? CrewComposition = null,
    decimal? StandardLaborHoursPerUnit = null,
    decimal? LaborConditioningFactor = null,
    string? LaborConditioningNotes = null,
    string? RequiredEquipmentNotes = null);

public sealed record UpdateCatalogItemRequest(
    string Name,
    string Unit,
    string TechnicalDescription,
    int SortOrder,
    string? SourceReferenceCode = null,
    string? LaborTrade = null,
    string? CrewComposition = null,
    decimal? StandardLaborHoursPerUnit = null,
    decimal? LaborConditioningFactor = null,
    string? LaborConditioningNotes = null,
    string? RequiredEquipmentNotes = null);

public sealed record UpsertItemResourceRequest(
    Guid CatalogResourceId,
    decimal Yield,
    decimal WastePercentage);

public sealed record CreateResourceRequest(
    string? Scope,
    string? Code,
    string Type,
    string Name,
    string Unit,
    string CurrencyCode,
    decimal UnitPrice,
    DateOnly EffectiveDate);

public sealed record UpdateResourceRequest(
    string Name,
    string Unit,
    string CurrencyCode,
    decimal UnitPrice,
    DateOnly EffectiveDate);

public sealed record CatalogExportResourceEntry(
    string Code,
    string Type,
    string Name,
    string Unit,
    string CurrencyCode,
    decimal UnitPrice,
    DateOnly EffectiveDate);

public sealed record CatalogExportItemResourceEntry(
    string ResourceCode,
    decimal Yield,
    decimal WastePercentage);

public sealed record CatalogExportItemEntry(
    string Code,
    string Name,
    string Unit,
    string TechnicalDescription,
    int SortOrder,
    IReadOnlyList<CatalogExportItemResourceEntry> Resources,
    string? SourceReferenceCode = null,
    string? LaborTrade = null,
    string? CrewComposition = null,
    decimal? StandardLaborHoursPerUnit = null,
    decimal? LaborConditioningFactor = null,
    string? LaborConditioningNotes = null,
    string? RequiredEquipmentNotes = null);

public sealed record CatalogExportSubChapterEntry(
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    IReadOnlyList<CatalogExportItemEntry> Items);

public sealed record CatalogExportChapterEntry(
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    IReadOnlyList<CatalogExportSubChapterEntry> SubChapters);

public sealed record CatalogExportTemplateEntry(
    string Typology,
    string Code,
    string Name,
    string Description,
    IReadOnlyList<CatalogExportChapterEntry> Chapters);

public sealed record CatalogExportDocument(
    string SchemaVersion,
    DateTimeOffset ExportedAtUtc,
    string Scope,
    IReadOnlyList<CatalogExportResourceEntry> Resources,
    IReadOnlyList<CatalogExportTemplateEntry> Templates);

public sealed record CatalogImportJsonRequest(
    bool DryRun,
    string? Scope,
    CatalogExportDocument Document);

public sealed record CatalogImportSqlBatchRequest(
    bool DryRun,
    string? Scope,
    string SqlScript);

public sealed record CatalogImportDiffEntry(
    string EntityType,
    string Code,
    string Action,
    string FieldSummary,
    decimal? OldUnitPrice,
    decimal? NewUnitPrice);

public sealed record CatalogImportResult(
    string SchemaVersion,
    bool Applied,
    int CreatedCount,
    int UpdatedCount,
    int UnchangedCount,
    IReadOnlyList<CatalogImportDiffEntry> Changes);
