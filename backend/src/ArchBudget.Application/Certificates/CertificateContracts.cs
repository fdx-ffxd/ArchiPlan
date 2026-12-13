namespace ArchBudget.Application.Certificates;

public sealed record CertifiableItemAvailabilityDto(
    Guid ProjectItemId,
    string ItemCode,
    string ItemName,
    string Unit,
    string SourceVersionCode,
    decimal ContractQuantity,
    decimal UnitPriceSnapshot,
    decimal PreviousCertifiedQuantity,
    decimal RemainingQuantity);

public sealed record WorkCertificateLineDto(
    Guid Id,
    Guid ProjectItemId,
    string ItemCode,
    string ItemName,
    string Unit,
    string SourceVersionCode,
    decimal ContractQuantity,
    decimal UnitPriceSnapshot,
    decimal PreviousCertifiedQuantity,
    decimal CurrentPeriodQuantity,
    decimal AccumulatedQuantity,
    decimal PreviousPercentage,
    decimal CurrentPercentage,
    decimal AccumulatedPercentage,
    decimal CurrentPeriodAmount,
    decimal AccumulatedAmount);

public sealed record WorkCertificateDto(
    Guid Id,
    Guid ProjectId,
    Guid BudgetVersionId,
    int SequenceNumber,
    string CertificateNumber,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly IssueDate,
    string Status,
    string BaseCurrencyCode,
    string SecondaryCurrencyCode,
    decimal AppliedExchangeRateValue,
    DateOnly AppliedExchangeRateDate,
    string AppliedExchangeRateType,
    string? IndexType,
    string? BaseIndexPeriodCode,
    string? CertIndexPeriodCode,
    decimal IndexAdjustmentFactor,
    decimal RetentionFundPercent,
    decimal AdvanceDeductionPercent,
    bool ApplyProportionalIndirects,
    bool ApplyProportionalFees,
    string? Notes,
    decimal DirectCurrentPeriodAmount,
    decimal DirectAccumulatedAmount,
    decimal ProportionalIndirectsAmount,
    decimal ProportionalFeesAmount,
    decimal SubtotalBeforeAdjustment,
    decimal IndexAdjustmentAmount,
    decimal GrossCurrentPeriodAmount,
    decimal RetentionFundAmount,
    decimal AdvanceDeductionAmount,
    decimal NetPayablePrimary,
    decimal NetPayableSecondary,
    decimal OverallPreviousPercent,
    decimal OverallCurrentPercent,
    decimal OverallAccumulatedPercent,
    string? FrozenHashSha256,
    DateTimeOffset? IssuedAtUtc,
    DateTimeOffset? VoidedAtUtc,
    string? VoidReason,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<WorkCertificateLineDto> Lines);

public sealed record CertificateLineInput(
    Guid ProjectItemId,
    decimal CurrentPeriodQuantity);

public sealed record CreateCertificateRequest(
    Guid BudgetVersionId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly IssueDate,
    Guid? ExchangeRateId,
    decimal? AppliedExchangeRateValue,
    DateOnly? AppliedExchangeRateDate,
    string? AppliedExchangeRateType,
    string? IndexType,
    Guid? BaseIndexPeriodId,
    Guid? CertIndexPeriodId,
    decimal RetentionFundPercent,
    decimal AdvanceDeductionPercent,
    bool ApplyProportionalIndirects,
    bool ApplyProportionalFees,
    string? Notes,
    IReadOnlyList<CertificateLineInput> Lines);

public sealed record UpdateCertificateRequest(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly IssueDate,
    Guid? ExchangeRateId,
    decimal? AppliedExchangeRateValue,
    DateOnly? AppliedExchangeRateDate,
    string? AppliedExchangeRateType,
    string? IndexType,
    Guid? BaseIndexPeriodId,
    Guid? CertIndexPeriodId,
    decimal RetentionFundPercent,
    decimal AdvanceDeductionPercent,
    bool ApplyProportionalIndirects,
    bool ApplyProportionalFees,
    string? Notes,
    IReadOnlyList<CertificateLineInput> Lines);

public sealed record VoidCertificateRequest(string? Reason);

public sealed record SignatureBlockDto(
    string RoleTitle,
    string CounterpartyName,
    string ClarificationLine);

public sealed record TriplicateCopyDto(
    int CopyNumber,
    string CopyLabel,
    string RecipientLabel,
    IReadOnlyList<SignatureBlockDto> SignatureBlocks);

public sealed record CertificateTriplicatePayloadDto(
    string StudioName,
    string? StudioRegistration,
    string? StudioAddress,
    string ProjectCode,
    string ProjectName,
    string ProjectLocation,
    string ClientName,
    string? ClientTaxId,
    WorkCertificateDto Certificate,
    IReadOnlyList<TriplicateCopyDto> Copies);
