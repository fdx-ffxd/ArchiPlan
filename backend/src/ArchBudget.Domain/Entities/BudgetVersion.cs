using System.Globalization;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.ValueObjects;

namespace ArchBudget.Domain.Entities;

public sealed class BudgetVersion : ITenantScopedEntity
{
    public const decimal DefaultFallbackExchangeRate = 1200.000000m;
    public const string DefaultExchangeRateType = "REFERENCIA";
    public const decimal DefaultWorkdayHours = 8.0000m;

    private readonly List<ProjectChapter> _chapters = [];
    private readonly List<IndirectCostItem> _indirectCostItems = [];

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid ProjectId { get; private set; }
    public Project? Project { get; private set; }
    public int VersionNumber { get; private set; }
    public string VersionCode { get; private set; } = string.Empty;
    public BudgetVersionType Type { get; private set; }
    public BudgetVersionStatus Status { get; private set; }
    public Guid? BaseVersionId { get; private set; }
    public DateTimeOffset? IssuedAtUtc { get; private set; }
    public string BaseCurrencyCode { get; private set; } = string.Empty;
    public string SecondaryCurrencyCode { get; private set; } = string.Empty;
    public Guid? ExchangeRateId { get; private set; }
    public ExchangeRate? ExchangeRate { get; private set; }
    public decimal AppliedExchangeRateValue { get; private set; }
    public DateOnly AppliedExchangeRateDate { get; private set; }
    public string AppliedExchangeRateType { get; private set; } = string.Empty;
    public string? AppliedExchangeRateSourceNote { get; private set; }
    public decimal MaterialsDirectTotal { get; private set; }
    public decimal LaborDirectTotal { get; private set; }
    public decimal EquipmentDirectTotal { get; private set; }
    public decimal SubcontractDirectTotal { get; private set; }
    public decimal DirectTotal { get; private set; }
    public decimal DirectTotalSecondary { get; private set; }
    public decimal IndirectTotalPrimary { get; private set; }
    public decimal IndirectTotalSecondary { get; private set; }
    public decimal GrandTotalPrimary { get; private set; }
    public decimal GrandTotalSecondary { get; private set; }
    public decimal WorkdayHours { get; private set; } = DefaultWorkdayHours;
    public bool IncludeSaturdays { get; private set; }
    public DateOnly? ProjectStartDate { get; private set; }
    public string? FrozenHashSha256 { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }
    public IReadOnlyCollection<ProjectChapter> Chapters => _chapters;
    public IReadOnlyCollection<IndirectCostItem> IndirectCostItems => _indirectCostItems;
    public ProfessionalFeeConfig? ProfessionalFeeConfig { get; private set; }

    private BudgetVersion()
    {
    }

    public static BudgetVersion Create(
        Guid tenantId,
        Guid projectId,
        int versionNumber,
        BudgetVersionType type,
        Guid? baseVersionId,
        string baseCurrencyCode,
        string secondaryCurrencyCode,
        DateTimeOffset createdAtUtc,
        Guid? exchangeRateId = null,
        decimal? appliedExchangeRateValue = null,
        DateOnly? appliedExchangeRateDate = null,
        string? appliedExchangeRateType = null,
        string? appliedExchangeRateSourceNote = null,
        decimal workdayHours = DefaultWorkdayHours,
        bool includeSaturdays = false,
        DateOnly? projectStartDate = null)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("El estudio (Tenant) es obligatorio.", nameof(tenantId));
        }

        if (projectId == Guid.Empty)
        {
            throw new ArgumentException("El proyecto asociado es obligatorio.", nameof(projectId));
        }

        if (versionNumber <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(versionNumber), versionNumber, "El número de versión debe ser mayor a cero.");
        }

        if (type == BudgetVersionType.Additional && !baseVersionId.HasValue)
        {
            throw new ArgumentException("Un adicional de obra debe vincularse a una versión base.", nameof(baseVersionId));
        }

        var normalizedBase = Money.Zero(baseCurrencyCode).CurrencyCode;
        var normalizedSecondary = Money.Zero(secondaryCurrencyCode).CurrencyCode;

        var defaultRate = string.Equals(normalizedBase, normalizedSecondary, StringComparison.Ordinal)
            ? 1.000000m
            : DefaultFallbackExchangeRate;
        var resolvedRate = appliedExchangeRateValue ?? defaultRate;
        if (resolvedRate <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(appliedExchangeRateValue),
                resolvedRate,
                "El tipo de cambio aplicado debe ser mayor a cero.");
        }

        var resolvedDate = appliedExchangeRateDate ?? DateOnly.FromDateTime(createdAtUtc.UtcDateTime);
        if (resolvedDate == default)
        {
            throw new ArgumentException("La fecha del tipo de cambio aplicado es obligatoria.", nameof(appliedExchangeRateDate));
        }

        var resolvedRateType = string.IsNullOrWhiteSpace(appliedExchangeRateType)
            ? DefaultExchangeRateType
            : ExchangeRate.NormalizeRateType(appliedExchangeRateType);

        var validatedWorkdayHours = ValidateWorkdayHours(workdayHours);

        var versionCode = type == BudgetVersionType.Base
            ? string.Create(CultureInfo.InvariantCulture, $"v{versionNumber}")
            : string.Create(CultureInfo.InvariantCulture, $"ADIC-{versionNumber:D2}");

        return new BudgetVersion
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = projectId,
            VersionNumber = versionNumber,
            VersionCode = versionCode,
            Type = type,
            Status = BudgetVersionStatus.Draft,
            BaseVersionId = baseVersionId,
            BaseCurrencyCode = normalizedBase,
            SecondaryCurrencyCode = normalizedSecondary,
            ExchangeRateId = exchangeRateId,
            AppliedExchangeRateValue = MoneyRounding.RoundRate(resolvedRate),
            AppliedExchangeRateDate = resolvedDate,
            AppliedExchangeRateType = resolvedRateType,
            AppliedExchangeRateSourceNote = string.IsNullOrWhiteSpace(appliedExchangeRateSourceNote)
                ? null
                : appliedExchangeRateSourceNote.Trim(),
            WorkdayHours = validatedWorkdayHours,
            IncludeSaturdays = includeSaturdays,
            ProjectStartDate = projectStartDate,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void UpdateWorkCalendar(
        decimal workdayHours,
        bool includeSaturdays,
        DateOnly? projectStartDate,
        DateTimeOffset updatedAtUtc)
    {
        EnsureMutable();

        WorkdayHours = ValidateWorkdayHours(workdayHours);
        IncludeSaturdays = includeSaturdays;
        ProjectStartDate = projectStartDate;
        UpdatedAtUtc = updatedAtUtc;
    }

    private static decimal ValidateWorkdayHours(decimal workdayHours)
    {
        if (workdayHours <= 0m || workdayHours > 24m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(workdayHours),
                workdayHours,
                "Las horas laborables por jornada deben ser mayores a 0 y no superar 24 horas.");
        }

        return MoneyRounding.RoundCurrency(workdayHours);
    }

    public bool IsMutable => Status == BudgetVersionStatus.Draft;

    public void EnsureMutable()
    {
        if (!IsMutable)
        {
            throw new InvalidOperationException(
                $"La versión {VersionCode} se encuentra en estado {Status.ToString().ToUpperInvariant()} y es inmutable. Para modificarla cree una nueva versión o un adicional de obra.");
        }
    }

    public void AssignExchangeRate(
        Guid? exchangeRateId,
        decimal rateValue,
        DateOnly effectiveDate,
        string rateType,
        string? sourceNote,
        DateTimeOffset updatedAtUtc)
    {
        EnsureMutable();

        if (rateValue <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(rateValue), rateValue, "El tipo de cambio debe ser mayor a cero.");
        }

        if (effectiveDate == default)
        {
            throw new ArgumentException("La fecha de vigencia del tipo de cambio es obligatoria.", nameof(effectiveDate));
        }

        ExchangeRateId = exchangeRateId;
        AppliedExchangeRateValue = MoneyRounding.RoundRate(rateValue);
        AppliedExchangeRateDate = effectiveDate;
        AppliedExchangeRateType = ExchangeRate.NormalizeRateType(rateType);
        AppliedExchangeRateSourceNote = string.IsNullOrWhiteSpace(sourceNote) ? null : sourceNote.Trim();
        UpdatedAtUtc = updatedAtUtc;
    }

    public void Issue(string snapshotHashSha256, DateTimeOffset issuedAtUtc)
    {
        if (Status == BudgetVersionStatus.Frozen)
        {
            throw new InvalidOperationException($"La versión {VersionCode} ya se encuentra CONGELADA.");
        }

        if (string.IsNullOrWhiteSpace(snapshotHashSha256))
        {
            throw new ArgumentException("El hash SHA-256 de snapshot es obligatorio.", nameof(snapshotHashSha256));
        }

        Status = BudgetVersionStatus.Issued;
        IssuedAtUtc = issuedAtUtc;
        FrozenHashSha256 = snapshotHashSha256.Trim().ToUpperInvariant();
        UpdatedAtUtc = issuedAtUtc;
    }

    public void Freeze(string snapshotHashSha256, DateTimeOffset frozenAtUtc)
    {
        if (Status == BudgetVersionStatus.Frozen)
        {
            throw new InvalidOperationException($"La versión {VersionCode} ya se encuentra CONGELADA.");
        }

        if (string.IsNullOrWhiteSpace(snapshotHashSha256))
        {
            throw new ArgumentException("El hash SHA-256 de snapshot es obligatorio.", nameof(snapshotHashSha256));
        }

        Status = BudgetVersionStatus.Frozen;
        IssuedAtUtc ??= frozenAtUtc;
        FrozenHashSha256 = snapshotHashSha256.Trim().ToUpperInvariant();
        UpdatedAtUtc = frozenAtUtc;
    }

    public void Touch(DateTimeOffset updatedAtUtc)
    {
        UpdatedAtUtc = updatedAtUtc;
    }

    public void ApplyCalculatedTotals(
        decimal materialsDirectTotal,
        decimal laborDirectTotal,
        decimal equipmentDirectTotal,
        decimal subcontractDirectTotal,
        decimal directTotal,
        decimal directTotalSecondary)
    {
        MaterialsDirectTotal = MoneyRounding.RoundCurrency(materialsDirectTotal);
        LaborDirectTotal = MoneyRounding.RoundCurrency(laborDirectTotal);
        EquipmentDirectTotal = MoneyRounding.RoundCurrency(equipmentDirectTotal);
        SubcontractDirectTotal = MoneyRounding.RoundCurrency(subcontractDirectTotal);
        DirectTotal = MoneyRounding.RoundCurrency(directTotal);
        DirectTotalSecondary = MoneyRounding.RoundCurrency(directTotalSecondary);
    }

    public void ApplyFinancialTotals(
        decimal indirectTotalPrimary,
        decimal indirectTotalSecondary,
        decimal grandTotalPrimary,
        decimal grandTotalSecondary)
    {
        IndirectTotalPrimary = MoneyRounding.RoundCurrency(indirectTotalPrimary);
        IndirectTotalSecondary = MoneyRounding.RoundCurrency(indirectTotalSecondary);
        GrandTotalPrimary = MoneyRounding.RoundCurrency(grandTotalPrimary);
        GrandTotalSecondary = MoneyRounding.RoundCurrency(grandTotalSecondary);
    }

    public void AttachProfessionalFeeConfig(ProfessionalFeeConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        ProfessionalFeeConfig = config;
    }

    public decimal CalculateDirectTotal() =>
        Calculators.BudgetCalculationEngine.Calculate(this).TotalPrimaryCurrency;
}
