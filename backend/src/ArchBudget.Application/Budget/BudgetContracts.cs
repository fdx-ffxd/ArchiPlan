namespace ArchBudget.Application.Budget;

public sealed record CalculatedApuLineDto(
    Guid Id,
    Guid? SourceCatalogResourceId,
    string ResourceCode,
    string ResourceType,
    string ResourceName,
    string Unit,
    string CurrencyCode,
    decimal NativeUnitPrice,
    decimal UnitPriceInBaseCurrency,
    decimal UnitPriceInSecondaryCurrency,
    decimal ConsumptionPerUnit,
    decimal TheoreticalWastePercent,
    decimal EffectiveQuantity,
    decimal LineDirectCost,
    decimal LineDirectCostSecondary);

public sealed record CalculatedItemDto(
    Guid Id,
    Guid SubChapterId,
    Guid? SourceCatalogItemId,
    string Code,
    string Name,
    string Unit,
    decimal TakeoffQuantity,
    string TechnicalDescription,
    int SortOrder,
    decimal MaterialsUnitCost,
    decimal LaborUnitCost,
    decimal EquipmentUnitCost,
    decimal SubcontractUnitCost,
    decimal ItemDirectUnitCost,
    decimal ItemDirectUnitCostSecondary,
    decimal ItemDirectTotal,
    decimal ItemDirectTotalSecondary,
    decimal IncidencePercent,
    IReadOnlyList<CalculatedApuLineDto> Lines,
    string? SourceReferenceCode = null,
    string LaborTrade = "ALBANILERIA",
    string CrewComposition = "",
    decimal StandardLaborHoursPerUnit = 0m,
    decimal LaborConditioningFactor = 1.000000m,
    decimal EffectiveLaborHoursPerUnit = 0m,
    string LaborConditioningNotes = "",
    string RequiredEquipmentNotes = "");

public sealed record CalculatedSubChapterDto(
    Guid Id,
    Guid ChapterId,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    decimal SubChapterDirectTotal,
    decimal SubChapterDirectTotalSecondary,
    decimal IncidencePercent,
    IReadOnlyList<CalculatedItemDto> Items);

public sealed record CalculatedChapterDto(
    Guid Id,
    Guid BudgetVersionId,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    decimal ChapterDirectTotal,
    decimal ChapterDirectTotalSecondary,
    decimal IncidencePercent,
    IReadOnlyList<CalculatedSubChapterDto> SubChapters);

public sealed record CalculatedBudgetTreeDto(
    Guid BudgetVersionId,
    Guid ProjectId,
    string VersionCode,
    string Type,
    string Status,
    string BaseCurrencyCode,
    string SecondaryCurrencyCode,
    string DisplayCurrencyCode,
    Guid? ExchangeRateId,
    decimal AppliedExchangeRateValue,
    DateOnly AppliedExchangeRateDate,
    string AppliedExchangeRateType,
    string? AppliedExchangeRateSourceNote,
    decimal MaterialsDirectTotal,
    decimal LaborDirectTotal,
    decimal EquipmentDirectTotal,
    decimal SubcontractDirectTotal,
    decimal ProjectDirectTotal,
    decimal TotalPrimaryCurrency,
    decimal TotalSecondaryCurrency,
    decimal MaterialsDirectTotalSecondary,
    decimal LaborDirectTotalSecondary,
    decimal EquipmentDirectTotalSecondary,
    decimal SubcontractDirectTotalSecondary,
    IReadOnlyList<CalculatedChapterDto> Chapters);

public sealed record CreateProjectChapterRequest(
    string? Code,
    string Name,
    string? Description,
    int SortOrder);

public sealed record UpdateProjectChapterRequest(
    string Name,
    string? Description,
    int SortOrder);

public sealed record CreateProjectSubChapterRequest(
    string? Code,
    string Name,
    string? Description,
    int SortOrder);

public sealed record UpdateProjectSubChapterRequest(
    string Name,
    string? Description,
    int SortOrder);

public sealed record CreateProjectItemRequest(
    string? Code,
    string Name,
    string Unit,
    decimal Quantity,
    string TechnicalDescription,
    int SortOrder,
    string? SourceReferenceCode = null,
    string? LaborTrade = null,
    string? CrewComposition = null,
    decimal? StandardLaborHoursPerUnit = null,
    decimal? LaborConditioningFactor = null,
    string? LaborConditioningNotes = null,
    string? RequiredEquipmentNotes = null,
    decimal? OfficialHoursPerUnit = null,
    decimal? HelperHoursPerUnit = null,
    int? DefaultOfficials = null,
    int? DefaultHelpers = null,
    int? RecommendedMaxCrews = null,
    int? TechnicalLagDays = null,
    string? ProductivitySourceReference = null);

public sealed record UpdateBudgetItemRequest(
    string? Code,
    string Name,
    string Unit,
    decimal Quantity,
    string TechnicalDescription,
    string? SourceReferenceCode = null,
    string? LaborTrade = null,
    string? CrewComposition = null,
    decimal? StandardLaborHoursPerUnit = null,
    decimal? LaborConditioningFactor = null,
    string? LaborConditioningNotes = null,
    string? RequiredEquipmentNotes = null,
    decimal? OfficialHoursPerUnit = null,
    decimal? HelperHoursPerUnit = null,
    int? DefaultOfficials = null,
    int? DefaultHelpers = null,
    int? RecommendedMaxCrews = null,
    int? TechnicalLagDays = null,
    string? ProductivitySourceReference = null);

public sealed record SyncItemLaborHoursRequest(Guid? ResourceId = null);

public sealed record ImportCatalogItemSelection(
    Guid CatalogItemId,
    decimal? InitialQuantity = null);

public sealed record ImportFromCatalogRequest(
    string? TemplateCode = null,
    IReadOnlyList<Guid>? ChapterIds = null,
    IReadOnlyList<Guid>? SubChapterIds = null,
    IReadOnlyList<ImportCatalogItemSelection>? Items = null);

public sealed record ImportFromCatalogResultDto(
    int ImportedChaptersCount,
    int ImportedSubChaptersCount,
    int ImportedItemsCount,
    int ImportedResourcesCount,
    int ReusedChaptersCount,
    int ReusedSubChaptersCount,
    decimal TotalDirectPrimary,
    decimal TotalIndirectPrimary,
    decimal TotalFeesAndContributionsPrimary,
    decimal GrandTotalPrimary,
    CalculatedBudgetTreeDto Tree);

public sealed record CreateProjectItemResourceRequest(
    Guid? CatalogResourceId,
    string? ResourceCode,
    string? ResourceType,
    string? ResourceName,
    string? Unit,
    string? CurrencyCode,
    decimal? UnitPrice,
    decimal ConsumptionPerUnit,
    decimal TheoreticalWastePercent);

public sealed record UpdateBudgetItemResourceRequest(
    string ResourceName,
    string Unit,
    string CurrencyCode,
    decimal UnitPrice,
    decimal Yield,
    decimal WastePercentage);
