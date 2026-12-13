using ArchBudget.Application.Budget;

namespace ArchBudget.Application.Financials;

// =========================================================================
// 1. PROFESSIONAL VIEW CONTRACT (FULL INTERNAL BREAKDOWN)
// =========================================================================

public sealed record IndirectCostItemDto(
    Guid Id,
    string Code,
    string Category,
    string Description,
    string CalculationMode,
    decimal Value,
    int ApplicationOrder,
    decimal BaseAmountAppliedPrimary,
    decimal CalculatedAmountPrimary,
    decimal CalculatedAmountSecondary,
    decimal CumulativeSubtotalAfterPrimary);

public sealed record ProfessionalFeeConfigDto(
    string FeeMode,
    string FeeBase,
    decimal FeeValue,
    string PensionContributionMode,
    decimal PensionContributionValue,
    string CollegeContributionMode,
    decimal CollegeContributionValue,
    string ClientGlobalIndirectLabel,
    bool ShowFeesAndContributionsInClientView);

public sealed record ProfessionalBudgetSummaryDto(
    CalculatedBudgetTreeDto DirectBudget,
    IReadOnlyList<IndirectCostItemDto> IndirectCostItems,
    ProfessionalFeeConfigDto FeeConfig,
    decimal DirectTotalPrimary,
    decimal DirectTotalSecondary,
    decimal IndirectTotalPrimary,
    decimal IndirectTotalSecondary,
    decimal WorkSubtotalPrimary,
    decimal WorkSubtotalSecondary,
    decimal ProfessionalFeesPrimary,
    decimal ProfessionalFeesSecondary,
    decimal PensionContributionPrimary,
    decimal PensionContributionSecondary,
    decimal CollegeContributionPrimary,
    decimal CollegeContributionSecondary,
    decimal TotalFeesAndContributionsPrimary,
    decimal TotalFeesAndContributionsSecondary,
    decimal GrandTotalPrimary,
    decimal GrandTotalSecondary);

// =========================================================================
// 2. SHIELDED CLIENT VIEW CONTRACT (ZERO INDIVIDUAL INDIRECTS, ZERO APUs)
// =========================================================================

public sealed record ClientBudgetItemDto(
    Guid Id,
    string Code,
    string Name,
    string Unit,
    decimal TakeoffQuantity,
    string TechnicalDescription,
    decimal UnitPricePrimary,
    decimal UnitPriceSecondary,
    decimal SubtotalPrimary,
    decimal SubtotalSecondary,
    decimal IncidencePercent);

public sealed record ClientBudgetSubChapterDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    decimal SubtotalPrimary,
    decimal SubtotalSecondary,
    decimal IncidencePercent,
    IReadOnlyList<ClientBudgetItemDto> Items);

public sealed record ClientBudgetChapterDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    decimal SubtotalPrimary,
    decimal SubtotalSecondary,
    decimal IncidencePercent,
    IReadOnlyList<ClientBudgetSubChapterDto> SubChapters);

public sealed record ClientGlobalIndirectCostItemDto(
    string Code,
    string Label,
    decimal AmountPrimary,
    decimal AmountSecondary,
    decimal IncidencePercent);

public sealed record ClientFeesAndContributionsDto(
    decimal ProfessionalFeesPrimary,
    decimal ProfessionalFeesSecondary,
    decimal PensionContributionPrimary,
    decimal PensionContributionSecondary,
    decimal CollegeContributionPrimary,
    decimal CollegeContributionSecondary,
    decimal TotalPrimary,
    decimal TotalSecondary);

public sealed record ClientBudgetSummaryDto(
    Guid BudgetVersionId,
    Guid ProjectId,
    string VersionCode,
    string Type,
    string Status,
    string BaseCurrencyCode,
    string SecondaryCurrencyCode,
    string DisplayCurrencyCode,
    decimal AppliedExchangeRateValue,
    DateOnly AppliedExchangeRateDate,
    string AppliedExchangeRateType,
    decimal DirectWorkTotalPrimary,
    decimal DirectWorkTotalSecondary,
    ClientGlobalIndirectCostItemDto GlobalIndirectCostItem,
    decimal WorkSubtotalPrimary,
    decimal WorkSubtotalSecondary,
    ClientFeesAndContributionsDto? FeesAndContributions,
    decimal ClientGrandTotalPrimary,
    decimal ClientGrandTotalSecondary,
    IReadOnlyList<ClientBudgetChapterDto> Chapters);

// =========================================================================
// 3. COMMAND REQUESTS
// =========================================================================

public sealed record CreateIndirectCostItemRequest(
    string? Code,
    string Category,
    string Description,
    string CalculationMode,
    decimal Value,
    int ApplicationOrder);

public sealed record UpdateIndirectCostItemRequest(
    string Category,
    string Description,
    string CalculationMode,
    decimal Value,
    int ApplicationOrder);

public sealed record UpdateProfessionalFeeConfigRequest(
    string FeeMode,
    string FeeBase,
    decimal FeeValue,
    string PensionContributionMode,
    decimal PensionContributionValue,
    string CollegeContributionMode,
    decimal CollegeContributionValue,
    string? ClientGlobalIndirectLabel,
    bool ShowFeesAndContributionsInClientView);
