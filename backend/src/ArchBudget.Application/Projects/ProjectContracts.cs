namespace ArchBudget.Application.Projects;

public sealed record ProjectSummaryDto(
    Guid Id,
    string Code,
    string Name,
    string Location,
    decimal CoveredAreaM2,
    decimal SemiCoveredAreaM2,
    string ClientName,
    Guid ActiveVersionId,
    string ActiveVersionCode,
    string ActiveVersionType,
    string ActiveVersionStatus,
    string BaseCurrencyCode,
    string SecondaryCurrencyCode,
    decimal DirectTotal,
    int VersionCount,
    DateTimeOffset CreatedAtUtc);

public sealed record BudgetVersionSummaryDto(
    Guid Id,
    int VersionNumber,
    string VersionCode,
    string Type,
    string Status,
    Guid? BaseVersionId,
    DateTimeOffset? IssuedAtUtc,
    string BaseCurrencyCode,
    string SecondaryCurrencyCode,
    string? FrozenHashSha256,
    decimal DirectTotal,
    DateTimeOffset CreatedAtUtc);

public sealed record ProjectItemResourceDto(
    Guid Id,
    Guid? SourceCatalogResourceId,
    string ResourceCode,
    string ResourceType,
    string ResourceName,
    string Unit,
    string CurrencyCode,
    decimal UnitPrice,
    decimal Yield,
    decimal WastePercentage,
    decimal DirectCost);

public sealed record ProjectItemDto(
    Guid Id,
    Guid ProjectSubChapterId,
    Guid? SourceCatalogItemId,
    string Code,
    string Name,
    string Unit,
    decimal Quantity,
    string TechnicalDescription,
    int SortOrder,
    decimal DirectUnitCost,
    decimal DirectSubtotal,
    IReadOnlyList<ProjectItemResourceDto> Resources,
    string? SourceReferenceCode = null,
    string LaborTrade = "ALBANILERIA",
    string CrewComposition = "",
    decimal StandardLaborHoursPerUnit = 0m,
    decimal LaborConditioningFactor = 1.000000m,
    decimal EffectiveLaborHoursPerUnit = 0m,
    string LaborConditioningNotes = "",
    string RequiredEquipmentNotes = "");

public sealed record ProjectSubChapterDto(
    Guid Id,
    Guid ProjectChapterId,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    IReadOnlyList<ProjectItemDto> Items);

public sealed record ProjectChapterDto(
    Guid Id,
    Guid BudgetVersionId,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    decimal DirectSubtotal,
    IReadOnlyList<ProjectSubChapterDto> SubChapters);

public sealed record BudgetVersionDetailDto(
    Guid Id,
    Guid ProjectId,
    int VersionNumber,
    string VersionCode,
    string Type,
    string Status,
    Guid? BaseVersionId,
    DateTimeOffset? IssuedAtUtc,
    string BaseCurrencyCode,
    string SecondaryCurrencyCode,
    string? FrozenHashSha256,
    decimal DirectTotal,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<ProjectChapterDto> Chapters);

public sealed record ProjectDetailDto(
    Guid Id,
    string Code,
    string Name,
    string Location,
    decimal CoveredAreaM2,
    decimal SemiCoveredAreaM2,
    string ClientName,
    string? ClientTaxId,
    string? ClientAddress,
    string? ClientContact,
    int ExecutionTermDays,
    int OfferValidityDays,
    string PaymentTerms,
    string Exclusions,
    string TechnicalNotes,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<BudgetVersionSummaryDto> Versions,
    BudgetVersionDetailDto SelectedVersion);

public sealed record CreateProjectRequest(
    string Name,
    string Location,
    decimal CoveredAreaM2,
    decimal SemiCoveredAreaM2,
    string ClientName,
    string? ClientTaxId,
    string? ClientAddress,
    string? ClientContact,
    int ExecutionTermDays,
    int OfferValidityDays,
    string? PaymentTerms,
    string? Exclusions,
    string? TechnicalNotes,
    string BaseCurrencyCode,
    string SecondaryCurrencyCode,
    IReadOnlyList<Guid> PresetTemplateIds);

public sealed record UpdateProjectRequest(
    string Name,
    string Location,
    decimal CoveredAreaM2,
    decimal SemiCoveredAreaM2,
    string ClientName,
    string? ClientTaxId,
    string? ClientAddress,
    string? ClientContact,
    int ExecutionTermDays,
    int OfferValidityDays,
    string? PaymentTerms,
    string? Exclusions,
    string? TechnicalNotes);

public sealed record ClonePresetsRequest(IReadOnlyList<Guid> PresetTemplateIds);

public sealed record CreateNextVersionRequest(Guid? SourceVersionId);

public sealed record CreateAdditionalVersionRequest(
    Guid BaseVersionId,
    IReadOnlyList<Guid>? PresetTemplateIds);

public sealed record SyncCatalogPricesRequest(bool DryRun);

public sealed record CatalogPriceSyncChangeDto(
    string ItemCode,
    string ResourceCode,
    string ResourceName,
    string OldCurrencyCode,
    string NewCurrencyCode,
    decimal OldUnitPrice,
    decimal NewUnitPrice);

public sealed record CatalogPriceSyncResult(
    bool Applied,
    int UpdatedCount,
    int UnchangedCount,
    IReadOnlyList<CatalogPriceSyncChangeDto> Changes);
