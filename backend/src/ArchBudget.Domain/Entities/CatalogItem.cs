using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed class CatalogItem : IGlobalOrTenantEntity
{
    public const decimal DefaultLaborConditioningFactor = 1.000000m;
    public const decimal MinLaborConditioningFactor = 0.100000m;
    public const int DefaultOfficialsCount = 1;
    public const int DefaultHelpersCount = 1;
    public const int DefaultRecommendedMaxCrews = 2;
    public const int MaxSourceReferenceCodeLength = 32;
    public const int MaxProductivitySourceReferenceLength = 200;

    private readonly List<CatalogItemResource> _itemResources = [];

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid SubChapterId { get; private set; }
    public CatalogSubChapter? SubChapter { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string? SourceReferenceCode { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Unit { get; private set; } = string.Empty;
    public string TechnicalDescription { get; private set; } = string.Empty;
    public string LaborTrade { get; private set; } = LaborTradeCatalog.DefaultCode;
    public string CrewComposition { get; private set; } = string.Empty;
    public decimal StandardLaborHoursPerUnit { get; private set; }
    public decimal OfficialHoursPerUnit { get; private set; }
    public decimal HelperHoursPerUnit { get; private set; }
    public int DefaultOfficials { get; private set; } = DefaultOfficialsCount;
    public int DefaultHelpers { get; private set; } = DefaultHelpersCount;
    public int RecommendedMaxCrews { get; private set; } = DefaultRecommendedMaxCrews;
    public int TechnicalLagDays { get; private set; }
    public string ProductivitySourceReference { get; private set; } = string.Empty;
    public decimal LaborConditioningFactor { get; private set; } = DefaultLaborConditioningFactor;
    public string LaborConditioningNotes { get; private set; } = string.Empty;
    public string RequiredEquipmentNotes { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }
    public IReadOnlyCollection<CatalogItemResource> ItemResources => _itemResources;

    public decimal EffectiveLaborHoursPerUnit => CalculateEffectiveLaborHoursPerUnit();

    private CatalogItem()
    {
    }

    public static CatalogItem Create(
        Guid? tenantId,
        Guid subChapterId,
        string parentSubChapterCode,
        string code,
        string name,
        string unit,
        string technicalDescription,
        int sortOrder,
        string? sourceReferenceCode = null,
        string? laborTrade = null,
        string? crewComposition = null,
        decimal standardLaborHoursPerUnit = 0m,
        decimal laborConditioningFactor = DefaultLaborConditioningFactor,
        string? laborConditioningNotes = null,
        string? requiredEquipmentNotes = null,
        decimal officialHoursPerUnit = 0m,
        decimal helperHoursPerUnit = 0m,
        int defaultOfficials = DefaultOfficialsCount,
        int defaultHelpers = DefaultHelpersCount,
        int recommendedMaxCrews = DefaultRecommendedMaxCrews,
        int technicalLagDays = 0,
        string? productivitySourceReference = null)
    {
        if (subChapterId == Guid.Empty)
        {
            throw new ArgumentException("El subrubro padre es obligatorio.", nameof(subChapterId));
        }

        var validCode = AlphanumericCodeGenerator.ValidateItemCode(code, parentSubChapterCode);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre del ítem es obligatorio.", nameof(name));
        }

        var normalizedUnit = UnitOfMeasure.Normalize(unit, nameof(unit));
        var normalizedSourceRef = NormalizeSourceReferenceCode(sourceReferenceCode);
        var normalizedTrade = laborTrade is null
            ? LaborTradeCatalog.DefaultCode
            : LaborTradeCatalog.NormalizeRequired(laborTrade, nameof(laborTrade));
        var (validatedHours, validatedFactor) = ValidateLaborMetrics(standardLaborHoursPerUnit, laborConditioningFactor);
        var productivity = ValidateCrewProductivity(
            officialHoursPerUnit,
            helperHoursPerUnit,
            defaultOfficials,
            defaultHelpers,
            recommendedMaxCrews,
            technicalLagDays,
            productivitySourceReference);

        var resolvedStandardHours = ResolveConsistentStandardLaborHours(
            validatedHours,
            productivity.OfficialHoursPerUnit,
            productivity.HelperHoursPerUnit);

        return new CatalogItem
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SubChapterId = subChapterId,
            Code = validCode,
            SourceReferenceCode = normalizedSourceRef,
            Name = name.Trim(),
            Unit = normalizedUnit,
            TechnicalDescription = technicalDescription?.Trim() ?? string.Empty,
            LaborTrade = normalizedTrade,
            CrewComposition = crewComposition?.Trim() ?? string.Empty,
            StandardLaborHoursPerUnit = resolvedStandardHours,
            OfficialHoursPerUnit = productivity.OfficialHoursPerUnit,
            HelperHoursPerUnit = productivity.HelperHoursPerUnit,
            DefaultOfficials = productivity.DefaultOfficials,
            DefaultHelpers = productivity.DefaultHelpers,
            RecommendedMaxCrews = productivity.RecommendedMaxCrews,
            TechnicalLagDays = productivity.TechnicalLagDays,
            ProductivitySourceReference = productivity.ProductivitySourceReference,
            LaborConditioningFactor = validatedFactor,
            LaborConditioningNotes = laborConditioningNotes?.Trim() ?? string.Empty,
            RequiredEquipmentNotes = requiredEquipmentNotes?.Trim() ?? string.Empty,
            SortOrder = sortOrder
        };
    }

    public void Update(
        string name,
        string unit,
        string technicalDescription,
        int sortOrder,
        string? sourceReferenceCode = null,
        string? laborTrade = null,
        string? crewComposition = null,
        decimal? standardLaborHoursPerUnit = null,
        decimal? laborConditioningFactor = null,
        string? laborConditioningNotes = null,
        string? requiredEquipmentNotes = null,
        bool updateSourceReferenceCode = false,
        decimal? officialHoursPerUnit = null,
        decimal? helperHoursPerUnit = null,
        int? defaultOfficials = null,
        int? defaultHelpers = null,
        int? recommendedMaxCrews = null,
        int? technicalLagDays = null,
        string? productivitySourceReference = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre del ítem es obligatorio.", nameof(name));
        }

        var normalizedUnit = UnitOfMeasure.Normalize(unit, nameof(unit));
        var resolvedTrade = laborTrade is null
            ? LaborTrade
            : LaborTradeCatalog.NormalizeRequired(laborTrade, nameof(laborTrade));
        var (validatedHours, validatedFactor) = ValidateLaborMetrics(
            standardLaborHoursPerUnit ?? StandardLaborHoursPerUnit,
            laborConditioningFactor ?? LaborConditioningFactor);
        var productivity = ValidateCrewProductivity(
            officialHoursPerUnit ?? OfficialHoursPerUnit,
            helperHoursPerUnit ?? HelperHoursPerUnit,
            defaultOfficials ?? DefaultOfficials,
            defaultHelpers ?? DefaultHelpers,
            recommendedMaxCrews ?? RecommendedMaxCrews,
            technicalLagDays ?? TechnicalLagDays,
            productivitySourceReference ?? ProductivitySourceReference);

        if (updateSourceReferenceCode || sourceReferenceCode is not null)
        {
            SourceReferenceCode = NormalizeSourceReferenceCode(sourceReferenceCode);
        }

        Name = name.Trim();
        Unit = normalizedUnit;
        TechnicalDescription = technicalDescription?.Trim() ?? string.Empty;
        LaborTrade = resolvedTrade;
        if (crewComposition is not null)
        {
            CrewComposition = crewComposition.Trim();
        }

        StandardLaborHoursPerUnit = officialHoursPerUnit.HasValue || helperHoursPerUnit.HasValue
            ? ResolveConsistentStandardLaborHours(
                validatedHours,
                productivity.OfficialHoursPerUnit,
                productivity.HelperHoursPerUnit)
            : validatedHours;
        OfficialHoursPerUnit = productivity.OfficialHoursPerUnit;
        HelperHoursPerUnit = productivity.HelperHoursPerUnit;
        DefaultOfficials = productivity.DefaultOfficials;
        DefaultHelpers = productivity.DefaultHelpers;
        RecommendedMaxCrews = productivity.RecommendedMaxCrews;
        TechnicalLagDays = productivity.TechnicalLagDays;
        ProductivitySourceReference = productivity.ProductivitySourceReference;
        LaborConditioningFactor = validatedFactor;
        if (laborConditioningNotes is not null)
        {
            LaborConditioningNotes = laborConditioningNotes.Trim();
        }

        if (requiredEquipmentNotes is not null)
        {
            RequiredEquipmentNotes = requiredEquipmentNotes.Trim();
        }

        SortOrder = sortOrder;
    }

    public decimal CalculateEffectiveLaborHoursPerUnit() =>
        MoneyRounding.RoundRate(StandardLaborHoursPerUnit * LaborConditioningFactor);

    public static string? NormalizeSourceReferenceCode(string? sourceReferenceCode)
    {
        if (string.IsNullOrWhiteSpace(sourceReferenceCode))
        {
            return null;
        }

        var trimmed = sourceReferenceCode.Trim();
        if (trimmed.Length > MaxSourceReferenceCodeLength)
        {
            throw new ArgumentException(
                $"El código de referencia origen no puede superar los {MaxSourceReferenceCodeLength} caracteres.",
                nameof(sourceReferenceCode));
        }

        return trimmed;
    }

    internal static decimal ResolveConsistentStandardLaborHours(
        decimal validatedHours,
        decimal officialHoursPerUnit,
        decimal helperHoursPerUnit) =>
        validatedHours > 0m
            ? validatedHours
            : (officialHoursPerUnit > 0m || helperHoursPerUnit > 0m
                ? MoneyRounding.RoundRate(officialHoursPerUnit + helperHoursPerUnit)
                : 0m);

    public static (decimal Hours, decimal Factor) ValidateLaborMetrics(
        decimal standardLaborHoursPerUnit,
        decimal laborConditioningFactor)
    {
        if (standardLaborHoursPerUnit < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(standardLaborHoursPerUnit),
                standardLaborHoursPerUnit,
                "Las horas estándar de mano de obra por unidad no pueden ser negativas.");
        }

        if (laborConditioningFactor < MinLaborConditioningFactor)
        {
            throw new ArgumentOutOfRangeException(
                nameof(laborConditioningFactor),
                laborConditioningFactor,
                $"El factor de condicionamiento de mano de obra debe ser mayor o igual a {MinLaborConditioningFactor:F6}.");
        }

        return (
            MoneyRounding.RoundRate(standardLaborHoursPerUnit),
            MoneyRounding.RoundRate(laborConditioningFactor));
    }

    public static (
        decimal OfficialHoursPerUnit,
        decimal HelperHoursPerUnit,
        int DefaultOfficials,
        int DefaultHelpers,
        int RecommendedMaxCrews,
        int TechnicalLagDays,
        string ProductivitySourceReference) ValidateCrewProductivity(
        decimal officialHoursPerUnit,
        decimal helperHoursPerUnit,
        int defaultOfficials,
        int defaultHelpers,
        int recommendedMaxCrews,
        int technicalLagDays,
        string? productivitySourceReference)
    {
        if (officialHoursPerUnit < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(officialHoursPerUnit),
                officialHoursPerUnit,
                "Las horas de oficial por unidad no pueden ser negativas.");
        }

        if (helperHoursPerUnit < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(helperHoursPerUnit),
                helperHoursPerUnit,
                "Las horas de ayudante por unidad no pueden ser negativas.");
        }

        if (defaultOfficials < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(defaultOfficials),
                defaultOfficials,
                "La dotación predeterminada de oficiales no puede ser negativa.");
        }

        if (defaultHelpers < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(defaultHelpers),
                defaultHelpers,
                "La dotación predeterminada de ayudantes no puede ser negativa.");
        }

        if (recommendedMaxCrews < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(recommendedMaxCrews),
                recommendedMaxCrews,
                "El máximo recomendado de cuadrillas debe ser al menos 1.");
        }

        if (technicalLagDays < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(technicalLagDays),
                technicalLagDays,
                "Los días de espera técnica (fraguado/curado/secado) no pueden ser negativos.");
        }

        var trimmedSource = productivitySourceReference?.Trim() ?? string.Empty;
        if (trimmedSource.Length > MaxProductivitySourceReferenceLength)
        {
            throw new ArgumentException(
                $"La referencia de productividad no puede superar los {MaxProductivitySourceReferenceLength} caracteres.",
                nameof(productivitySourceReference));
        }

        return (
            MoneyRounding.RoundRate(officialHoursPerUnit),
            MoneyRounding.RoundRate(helperHoursPerUnit),
            defaultOfficials,
            defaultHelpers,
            recommendedMaxCrews,
            technicalLagDays,
            trimmedSource);
    }
}
