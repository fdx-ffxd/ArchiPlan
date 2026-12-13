namespace ArchBudget.Application.Economics;

public sealed record ExchangeRateDto(
    Guid Id,
    string Scope,
    string BaseCurrency,
    string QuoteCurrency,
    DateOnly EffectiveDate,
    decimal Rate,
    string RateType,
    string? SourceNote,
    DateTimeOffset CreatedAtUtc);

public sealed record CreateExchangeRateRequest(
    string? Scope,
    string BaseCurrency,
    string QuoteCurrency,
    DateOnly EffectiveDate,
    decimal Rate,
    string RateType,
    string? SourceNote);

public sealed record UpdateExchangeRateRequest(
    decimal Rate,
    string? SourceNote);

public sealed record AssignVersionExchangeRateRequest(
    Guid ExchangeRateId);

public sealed record PriceIndexRecordDto(
    Guid Id,
    string Scope,
    string IndexType,
    int PeriodYear,
    int PeriodMonth,
    string PeriodCode,
    decimal IndexValue,
    decimal MonthlyVariationPercent,
    string Source,
    DateTimeOffset CreatedAtUtc);

public sealed record CreatePriceIndexRequest(
    string? Scope,
    string IndexType,
    int PeriodYear,
    int PeriodMonth,
    decimal IndexValue,
    decimal? MonthlyVariationPercent,
    string Source);

public sealed record UpdatePriceIndexRequest(
    decimal IndexValue,
    decimal MonthlyVariationPercent,
    string Source);

public sealed record ApplyIndexationRequest(
    string IndexType,
    Guid BasePeriodId,
    Guid TargetPeriodId,
    string TargetScope,
    bool DryRun);

public sealed record IndexationLineChangeDto(
    Guid ItemId,
    string ItemCode,
    Guid ResourceId,
    string ResourceCode,
    string ResourceType,
    string ResourceName,
    string CurrencyCode,
    decimal OldUnitPrice,
    decimal NewUnitPrice,
    decimal PriceDelta);

public sealed record IndexationResultDto(
    string IndexType,
    string BasePeriodCode,
    decimal BaseIndexValue,
    string TargetPeriodCode,
    decimal TargetIndexValue,
    decimal Factor,
    string TargetScope,
    bool Applied,
    int AffectedResourcesCount,
    int SkippedResourcesCount,
    string BaseCurrencyCode,
    string SecondaryCurrencyCode,
    decimal OldDirectTotalPrimary,
    decimal NewDirectTotalPrimary,
    decimal OldDirectTotalSecondary,
    decimal NewDirectTotalSecondary,
    decimal DeltaPrimary,
    decimal DeltaPercent,
    IReadOnlyList<IndexationLineChangeDto> Changes);

public sealed record EconomicExportExchangeRateEntry(
    string BaseCurrency,
    string QuoteCurrency,
    DateOnly EffectiveDate,
    decimal Rate,
    string RateType,
    string? SourceNote);

public sealed record EconomicExportPriceIndexEntry(
    string IndexType,
    int PeriodYear,
    int PeriodMonth,
    decimal IndexValue,
    decimal MonthlyVariationPercent,
    string Source);

public sealed record EconomicExportDocument(
    string SchemaVersion,
    DateTimeOffset ExportedAtUtc,
    string Scope,
    IReadOnlyList<EconomicExportExchangeRateEntry> ExchangeRates,
    IReadOnlyList<EconomicExportPriceIndexEntry> PriceIndices);

public sealed record EconomicImportJsonRequest(
    string? Scope,
    bool DryRun,
    EconomicExportDocument Document);

public sealed record EconomicImportSqlRequest(
    string? Scope,
    bool DryRun,
    string SqlScript);

public sealed record EconomicImportDiffEntry(
    string EntityKind,
    string Key,
    string Action,
    decimal? OldValue,
    decimal NewValue,
    string Detail);

public sealed record EconomicImportResult(
    bool Applied,
    int CreatedCount,
    int UpdatedCount,
    int UnchangedCount,
    IReadOnlyList<EconomicImportDiffEntry> Changes);
