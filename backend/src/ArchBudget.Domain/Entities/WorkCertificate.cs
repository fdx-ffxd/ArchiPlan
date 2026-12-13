using System.Globalization;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Domain.Entities;

public enum WorkCertificateStatus
{
    Draft = 1,
    Issued = 2,
    Voided = 3
}

public sealed class WorkCertificate : ITenantScopedEntity
{
    private readonly List<WorkCertificateLine> _lines = [];

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid ProjectId { get; private set; }
    public Guid BudgetVersionId { get; private set; }
    public int SequenceNumber { get; private set; }
    public string CertificateNumber { get; private set; } = string.Empty;
    public DateOnly PeriodStart { get; private set; }
    public DateOnly PeriodEnd { get; private set; }
    public DateOnly IssueDate { get; private set; }
    public WorkCertificateStatus Status { get; private set; }

    public string BaseCurrencyCode { get; private set; } = string.Empty;
    public string SecondaryCurrencyCode { get; private set; } = string.Empty;
    public decimal AppliedExchangeRateValue { get; private set; }
    public DateOnly AppliedExchangeRateDate { get; private set; }
    public string AppliedExchangeRateType { get; private set; } = string.Empty;

    public string? IndexType { get; private set; }
    public string? BaseIndexPeriodCode { get; private set; }
    public string? CertIndexPeriodCode { get; private set; }
    public decimal IndexAdjustmentFactor { get; private set; }

    public decimal RetentionFundPercent { get; private set; }
    public decimal AdvanceDeductionPercent { get; private set; }
    public bool ApplyProportionalIndirects { get; private set; }
    public bool ApplyProportionalFees { get; private set; }
    public string? Notes { get; private set; }

    public decimal DirectCurrentPeriodAmount { get; private set; }
    public decimal DirectAccumulatedAmount { get; private set; }
    public decimal ProportionalIndirectsAmount { get; private set; }
    public decimal ProportionalFeesAmount { get; private set; }
    public decimal SubtotalBeforeAdjustment { get; private set; }
    public decimal IndexAdjustmentAmount { get; private set; }
    public decimal GrossCurrentPeriodAmount { get; private set; }
    public decimal RetentionFundAmount { get; private set; }
    public decimal AdvanceDeductionAmount { get; private set; }
    public decimal NetPayablePrimary { get; private set; }
    public decimal NetPayableSecondary { get; private set; }
    public decimal OverallPreviousPercent { get; private set; }
    public decimal OverallCurrentPercent { get; private set; }
    public decimal OverallAccumulatedPercent { get; private set; }

    public string? FrozenHashSha256 { get; private set; }
    public DateTimeOffset? IssuedAtUtc { get; private set; }
    public DateTimeOffset? VoidedAtUtc { get; private set; }
    public string? VoidReason { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }
    public IReadOnlyCollection<WorkCertificateLine> Lines => _lines;

    private WorkCertificate()
    {
    }

    public static WorkCertificate Create(
        Guid tenantId,
        Guid projectId,
        Guid budgetVersionId,
        int sequenceNumber,
        DateOnly periodStart,
        DateOnly periodEnd,
        DateOnly issueDate,
        string baseCurrencyCode,
        string secondaryCurrencyCode,
        decimal appliedExchangeRateValue,
        DateOnly appliedExchangeRateDate,
        string appliedExchangeRateType,
        string? indexType,
        string? baseIndexPeriodCode,
        string? certIndexPeriodCode,
        decimal indexAdjustmentFactor,
        decimal retentionFundPercent,
        decimal advanceDeductionPercent,
        bool applyProportionalIndirects,
        bool applyProportionalFees,
        string? notes,
        DateTimeOffset createdAtUtc)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("El estudio (Tenant) es obligatorio.", nameof(tenantId));
        }

        if (projectId == Guid.Empty)
        {
            throw new ArgumentException("El proyecto es obligatorio.", nameof(projectId));
        }

        if (budgetVersionId == Guid.Empty)
        {
            throw new ArgumentException("La versión base de presupuesto es obligatoria.", nameof(budgetVersionId));
        }

        if (sequenceNumber <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sequenceNumber), sequenceNumber, "El número correlativo del certificado debe ser mayor a cero.");
        }

        ValidatePeriodAndFinancials(
            periodStart,
            periodEnd,
            issueDate,
            appliedExchangeRateValue,
            appliedExchangeRateDate,
            indexAdjustmentFactor,
            retentionFundPercent,
            advanceDeductionPercent);

        var normalizedBase = Money.Zero(baseCurrencyCode).CurrencyCode;
        var normalizedSec = Money.Zero(secondaryCurrencyCode).CurrencyCode;
        var normalizedRateType = ExchangeRate.NormalizeRateType(appliedExchangeRateType);
        var certNumber = string.Create(CultureInfo.InvariantCulture, $"CERT-{sequenceNumber:D3}");

        return new WorkCertificate
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = projectId,
            BudgetVersionId = budgetVersionId,
            SequenceNumber = sequenceNumber,
            CertificateNumber = certNumber,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            IssueDate = issueDate,
            Status = WorkCertificateStatus.Draft,
            BaseCurrencyCode = normalizedBase,
            SecondaryCurrencyCode = normalizedSec,
            AppliedExchangeRateValue = MoneyRounding.RoundRate(appliedExchangeRateValue),
            AppliedExchangeRateDate = appliedExchangeRateDate,
            AppliedExchangeRateType = normalizedRateType,
            IndexType = string.IsNullOrWhiteSpace(indexType) ? null : indexType.Trim().ToUpperInvariant(),
            BaseIndexPeriodCode = string.IsNullOrWhiteSpace(baseIndexPeriodCode) ? null : baseIndexPeriodCode.Trim(),
            CertIndexPeriodCode = string.IsNullOrWhiteSpace(certIndexPeriodCode) ? null : certIndexPeriodCode.Trim(),
            IndexAdjustmentFactor = MoneyRounding.RoundRate(indexAdjustmentFactor),
            RetentionFundPercent = MoneyRounding.RoundPercentage(retentionFundPercent),
            AdvanceDeductionPercent = MoneyRounding.RoundPercentage(advanceDeductionPercent),
            ApplyProportionalIndirects = applyProportionalIndirects,
            ApplyProportionalFees = applyProportionalFees,
            Notes = TrimOptional(notes, 500),
            CreatedAtUtc = createdAtUtc
        };
    }

    public bool IsMutable => Status == WorkCertificateStatus.Draft;

    public void EnsureMutable()
    {
        if (!IsMutable)
        {
            throw new InvalidOperationException(
                $"El certificado {CertificateNumber} se encuentra en estado {Status.ToString().ToUpperInvariant()} y es inmutable.");
        }
    }

    public void UpdateHeader(
        DateOnly periodStart,
        DateOnly periodEnd,
        DateOnly issueDate,
        decimal appliedExchangeRateValue,
        DateOnly appliedExchangeRateDate,
        string appliedExchangeRateType,
        string? indexType,
        string? baseIndexPeriodCode,
        string? certIndexPeriodCode,
        decimal indexAdjustmentFactor,
        decimal retentionFundPercent,
        decimal advanceDeductionPercent,
        bool applyProportionalIndirects,
        bool applyProportionalFees,
        string? notes,
        DateTimeOffset updatedAtUtc)
    {
        EnsureMutable();

        ValidatePeriodAndFinancials(
            periodStart,
            periodEnd,
            issueDate,
            appliedExchangeRateValue,
            appliedExchangeRateDate,
            indexAdjustmentFactor,
            retentionFundPercent,
            advanceDeductionPercent);

        PeriodStart = periodStart;
        PeriodEnd = periodEnd;
        IssueDate = issueDate;
        AppliedExchangeRateValue = MoneyRounding.RoundRate(appliedExchangeRateValue);
        AppliedExchangeRateDate = appliedExchangeRateDate;
        AppliedExchangeRateType = ExchangeRate.NormalizeRateType(appliedExchangeRateType);
        IndexType = string.IsNullOrWhiteSpace(indexType) ? null : indexType.Trim().ToUpperInvariant();
        BaseIndexPeriodCode = string.IsNullOrWhiteSpace(baseIndexPeriodCode) ? null : baseIndexPeriodCode.Trim();
        CertIndexPeriodCode = string.IsNullOrWhiteSpace(certIndexPeriodCode) ? null : certIndexPeriodCode.Trim();
        IndexAdjustmentFactor = MoneyRounding.RoundRate(indexAdjustmentFactor);
        RetentionFundPercent = MoneyRounding.RoundPercentage(retentionFundPercent);
        AdvanceDeductionPercent = MoneyRounding.RoundPercentage(advanceDeductionPercent);
        ApplyProportionalIndirects = applyProportionalIndirects;
        ApplyProportionalFees = applyProportionalFees;
        Notes = TrimOptional(notes, 500);
        UpdatedAtUtc = updatedAtUtc;
    }

    public void ReplaceLines(IEnumerable<WorkCertificateLine> lines)
    {
        EnsureMutable();
        _lines.Clear();
        _lines.AddRange(lines);
    }

    public void ApplyCalculatedTotals(
        decimal directCurrentPeriodAmount,
        decimal directAccumulatedAmount,
        decimal proportionalIndirectsAmount,
        decimal proportionalFeesAmount,
        decimal subtotalBeforeAdjustment,
        decimal indexAdjustmentAmount,
        decimal grossCurrentPeriodAmount,
        decimal retentionFundAmount,
        decimal advanceDeductionAmount,
        decimal netPayablePrimary,
        decimal netPayableSecondary,
        decimal overallPreviousPercent,
        decimal overallCurrentPercent,
        decimal overallAccumulatedPercent)
    {
        DirectCurrentPeriodAmount = MoneyRounding.RoundCurrency(directCurrentPeriodAmount);
        DirectAccumulatedAmount = MoneyRounding.RoundCurrency(directAccumulatedAmount);
        ProportionalIndirectsAmount = MoneyRounding.RoundCurrency(proportionalIndirectsAmount);
        ProportionalFeesAmount = MoneyRounding.RoundCurrency(proportionalFeesAmount);
        SubtotalBeforeAdjustment = MoneyRounding.RoundCurrency(subtotalBeforeAdjustment);
        IndexAdjustmentAmount = MoneyRounding.RoundCurrency(indexAdjustmentAmount);
        GrossCurrentPeriodAmount = MoneyRounding.RoundCurrency(grossCurrentPeriodAmount);
        RetentionFundAmount = MoneyRounding.RoundCurrency(retentionFundAmount);
        AdvanceDeductionAmount = MoneyRounding.RoundCurrency(advanceDeductionAmount);
        NetPayablePrimary = MoneyRounding.RoundCurrency(netPayablePrimary);
        NetPayableSecondary = MoneyRounding.RoundCurrency(netPayableSecondary);
        OverallPreviousPercent = MoneyRounding.RoundPercentage(overallPreviousPercent);
        OverallCurrentPercent = MoneyRounding.RoundPercentage(overallCurrentPercent);
        OverallAccumulatedPercent = MoneyRounding.RoundPercentage(overallAccumulatedPercent);
    }

    public void Issue(string snapshotHashSha256, DateTimeOffset issuedAtUtc)
    {
        EnsureMutable();

        if (_lines.Count == 0)
        {
            throw new InvalidOperationException("No se puede emitir un certificado sin ítems certificados.");
        }

        if (string.IsNullOrWhiteSpace(snapshotHashSha256))
        {
            throw new ArgumentException("El hash SHA-256 de emisión es obligatorio.", nameof(snapshotHashSha256));
        }

        Status = WorkCertificateStatus.Issued;
        FrozenHashSha256 = snapshotHashSha256.Trim().ToUpperInvariant();
        IssuedAtUtc = issuedAtUtc;
        UpdatedAtUtc = issuedAtUtc;
    }

    public void Void(string? reason, DateTimeOffset voidedAtUtc)
    {
        if (Status == WorkCertificateStatus.Voided)
        {
            throw new InvalidOperationException($"El certificado {CertificateNumber} ya se encuentra ANULADO.");
        }

        Status = WorkCertificateStatus.Voided;
        VoidReason = TrimOptional(reason, 256) ?? "Anulado por el profesional";
        VoidedAtUtc = voidedAtUtc;
        UpdatedAtUtc = voidedAtUtc;
    }

    private static void ValidatePeriodAndFinancials(
        DateOnly periodStart,
        DateOnly periodEnd,
        DateOnly issueDate,
        decimal appliedExchangeRateValue,
        DateOnly appliedExchangeRateDate,
        decimal indexAdjustmentFactor,
        decimal retentionFundPercent,
        decimal advanceDeductionPercent)
    {
        if (periodStart == default || periodEnd == default || issueDate == default)
        {
            throw new ArgumentException("Las fechas de período y emisión del certificado son obligatorias.");
        }

        if (periodEnd < periodStart)
        {
            throw new ArgumentException("La fecha de fin del período no puede ser anterior a la fecha de inicio.");
        }

        if (appliedExchangeRateValue <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(appliedExchangeRateValue), appliedExchangeRateValue, "El tipo de cambio aplicado debe ser mayor a cero.");
        }

        if (appliedExchangeRateDate == default)
        {
            throw new ArgumentException("La fecha del tipo de cambio es obligatoria.", nameof(appliedExchangeRateDate));
        }

        if (indexAdjustmentFactor <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(indexAdjustmentFactor), indexAdjustmentFactor, "El coeficiente de ajuste debe ser mayor a cero.");
        }

        if (retentionFundPercent < 0m || retentionFundPercent > 100m)
        {
            throw new ArgumentOutOfRangeException(nameof(retentionFundPercent), retentionFundPercent, "El fondo de reparo debe estar entre 0 y 100 %.");
        }

        if (advanceDeductionPercent < 0m || advanceDeductionPercent > 100m)
        {
            throw new ArgumentOutOfRangeException(nameof(advanceDeductionPercent), advanceDeductionPercent, "La deducción de anticipo debe estar entre 0 y 100 %.");
        }
    }

    private static string? TrimOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }
}
