using ArchBudget.Application.Budget;

namespace ArchBudget.Application.Procurement;

public sealed record ExplodedResourceParticipationDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string ItemUnit,
    decimal ItemTakeoffQuantity,
    decimal ConsumptionPerUnit,
    decimal TheoreticalWastePercent,
    decimal NetQuantity,
    decimal WasteQuantity,
    decimal GrossQuantity,
    string NativeCurrencyCode,
    decimal NativeUnitPrice,
    decimal UnitPriceInBaseCurrency,
    decimal CostBase,
    decimal CostSecondary);

public sealed record ExplodedResourceDto(
    string ResourceCode,
    string ResourceType,
    string ResourceName,
    string Unit,
    decimal NetQuantity,
    decimal WasteQuantity,
    decimal GrossQuantity,
    decimal WeightedUnitPriceBase,
    decimal TotalCostBase,
    decimal TotalCostSecondary,
    decimal IncidencePercent,
    decimal CumulativeIncidencePercent,
    string AbcClass,
    IReadOnlyList<ExplodedResourceParticipationDto> Participations);

public sealed record ResourceExplosionDto(
    Guid BudgetVersionId,
    Guid ProjectId,
    string VersionCode,
    string Status,
    string BaseCurrencyCode,
    string SecondaryCurrencyCode,
    decimal AppliedExchangeRateValue,
    DateOnly AppliedExchangeRateDate,
    string AppliedExchangeRateType,
    decimal MaterialsTotalBase,
    decimal MaterialsTotalSecondary,
    decimal LaborTotalBase,
    decimal LaborTotalSecondary,
    decimal LaborTotalQuantity,
    decimal EquipmentTotalBase,
    decimal EquipmentTotalSecondary,
    decimal SubcontractTotalBase,
    decimal SubcontractTotalSecondary,
    decimal ProjectDirectTotalBase,
    decimal ProjectDirectTotalSecondary,
    decimal ExplodedTotalBase,
    decimal ExplodedTotalSecondary,
    IReadOnlyList<ExplodedResourceDto> Resources);

public sealed record SupplierQuoteDto(
    Guid Id,
    Guid SupplierId,
    string SupplierName,
    string ResourceCode,
    string ResourceName,
    string Unit,
    string CurrencyCode,
    decimal UnitPrice,
    DateOnly QuoteDate,
    DateOnly? ValidUntilDate,
    string? PaymentTerms,
    string? Notes,
    DateTimeOffset CreatedAtUtc);

public sealed record SupplierDto(
    Guid Id,
    string LegalName,
    string? TaxId,
    string Specialty,
    string? ContactName,
    string? Email,
    string? Phone,
    string? Notes,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<SupplierQuoteDto> Quotes);

public sealed record ResourceQuoteComparisonDto(
    string ResourceCode,
    string ResourceName,
    string Unit,
    Guid BestQuoteId,
    string BestSupplierName,
    string BestCurrencyCode,
    decimal BestUnitPrice,
    IReadOnlyList<SupplierQuoteDto> Quotes);

public sealed record CreateSupplierRequest(
    string LegalName,
    string? TaxId,
    string Specialty,
    string? ContactName,
    string? Email,
    string? Phone,
    string? Notes);

public sealed record UpdateSupplierRequest(
    string LegalName,
    string? TaxId,
    string Specialty,
    string? ContactName,
    string? Email,
    string? Phone,
    string? Notes);

public sealed record CreateSupplierQuoteRequest(
    string ResourceCode,
    string ResourceName,
    string Unit,
    string CurrencyCode,
    decimal UnitPrice,
    DateOnly QuoteDate,
    DateOnly? ValidUntilDate,
    string? PaymentTerms,
    string? Notes);

public sealed record UpdateSupplierQuoteRequest(
    string ResourceName,
    string Unit,
    string CurrencyCode,
    decimal UnitPrice,
    DateOnly QuoteDate,
    DateOnly? ValidUntilDate,
    string? PaymentTerms,
    string? Notes);

public sealed record ApplySupplierQuoteRequest(Guid SupplierQuoteId);

public sealed record ApplySupplierQuoteResultDto(
    Guid SupplierQuoteId,
    string SupplierName,
    string ResourceCode,
    string CurrencyCode,
    decimal AppliedUnitPrice,
    int UpdatedApuLinesCount,
    decimal PreviousDirectTotal,
    decimal NewDirectTotal,
    CalculatedBudgetTreeDto UpdatedTree);
