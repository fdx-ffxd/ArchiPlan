using ArchBudget.Domain.Common;

namespace ArchBudget.Domain.Entities;

public sealed class ProjectItem : ITenantScopedEntity
{
    private readonly List<ProjectItemResource> _resources = [];

    public Guid Id { get; private set; }
    public Guid? TenantId { get; private set; }
    public Guid ProjectSubChapterId { get; private set; }
    public ProjectSubChapter? ProjectSubChapter { get; private set; }
    public Guid? SourceCatalogItemId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string? SourceReferenceCode { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Unit { get; private set; } = string.Empty;
    public decimal Quantity { get; private set; }
    public string TechnicalDescription { get; private set; } = string.Empty;
    public string LaborTrade { get; private set; } = LaborTradeCatalog.DefaultCode;
    public string CrewComposition { get; private set; } = string.Empty;
    public decimal StandardLaborHoursPerUnit { get; private set; }
    public decimal OfficialHoursPerUnit { get; private set; }
    public decimal HelperHoursPerUnit { get; private set; }
    public int DefaultOfficials { get; private set; } = CatalogItem.DefaultOfficialsCount;
    public int DefaultHelpers { get; private set; } = CatalogItem.DefaultHelpersCount;
    public int RecommendedMaxCrews { get; private set; } = CatalogItem.DefaultRecommendedMaxCrews;
    public int TechnicalLagDays { get; private set; }
    public string ProductivitySourceReference { get; private set; } = string.Empty;
    public decimal LaborConditioningFactor { get; private set; } = CatalogItem.DefaultLaborConditioningFactor;
    public string LaborConditioningNotes { get; private set; } = string.Empty;
    public string RequiredEquipmentNotes { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }
    public decimal MaterialsUnitCost { get; private set; }
    public decimal LaborUnitCost { get; private set; }
    public decimal EquipmentUnitCost { get; private set; }
    public decimal SubcontractUnitCost { get; private set; }
    public decimal DirectUnitCost { get; private set; }
    public decimal DirectTotal { get; private set; }
    public IReadOnlyCollection<ProjectItemResource> Resources => _resources;

    public decimal EffectiveLaborHoursPerUnit => CalculateEffectiveLaborHoursPerUnit();

    private ProjectItem()
    {
    }

    public static ProjectItem Create(
        Guid tenantId,
        Guid projectSubChapterId,
        Guid? sourceCatalogItemId,
        string parentSubChapterCode,
        string code,
        string name,
        string unit,
        decimal quantity,
        string technicalDescription,
        int sortOrder,
        string? sourceReferenceCode = null,
        string? laborTrade = null,
        string? crewComposition = null,
        decimal standardLaborHoursPerUnit = 0m,
        decimal laborConditioningFactor = CatalogItem.DefaultLaborConditioningFactor,
        string? laborConditioningNotes = null,
        string? requiredEquipmentNotes = null,
        decimal officialHoursPerUnit = 0m,
        decimal helperHoursPerUnit = 0m,
        int defaultOfficials = CatalogItem.DefaultOfficialsCount,
        int defaultHelpers = CatalogItem.DefaultHelpersCount,
        int recommendedMaxCrews = CatalogItem.DefaultRecommendedMaxCrews,
        int technicalLagDays = 0,
        string? productivitySourceReference = null)
    {
        var validCode = AlphanumericCodeGenerator.ValidateItemCode(code, parentSubChapterCode);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("El nombre del ítem es obligatorio.", nameof(name));
        }

        var normalizedUnit = UnitOfMeasure.Normalize(unit, nameof(unit));

        if (quantity < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "La cantidad de cómputo no puede ser negativa.");
        }

        var normalizedSourceRef = CatalogItem.NormalizeSourceReferenceCode(sourceReferenceCode);
        var normalizedTrade = laborTrade is null
            ? LaborTradeCatalog.DefaultCode
            : LaborTradeCatalog.NormalizeRequired(laborTrade, nameof(laborTrade));
        var (validatedHours, validatedFactor) = CatalogItem.ValidateLaborMetrics(
            standardLaborHoursPerUnit,
            laborConditioningFactor);
        var productivity = CatalogItem.ValidateCrewProductivity(
            officialHoursPerUnit,
            helperHoursPerUnit,
            defaultOfficials,
            defaultHelpers,
            recommendedMaxCrews,
            technicalLagDays,
            productivitySourceReference);

        var resolvedStandardHours = CatalogItem.ResolveConsistentStandardLaborHours(
            validatedHours,
            productivity.OfficialHoursPerUnit,
            productivity.HelperHoursPerUnit);

        return new ProjectItem
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectSubChapterId = projectSubChapterId,
            SourceCatalogItemId = sourceCatalogItemId,
            Code = validCode,
            SourceReferenceCode = normalizedSourceRef,
            Name = name.Trim(),
            Unit = normalizedUnit,
            Quantity = MoneyRounding.RoundQuantity(quantity),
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
        decimal quantity,
        string technicalDescription,
        string? newCode = null,
        string? parentSubChapterCode = null,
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

        if (quantity < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "La cantidad de cómputo no puede ser negativa.");
        }

        var resolvedTrade = laborTrade is null
            ? LaborTrade
            : LaborTradeCatalog.NormalizeRequired(laborTrade, nameof(laborTrade));
        var (validatedHours, validatedFactor) = CatalogItem.ValidateLaborMetrics(
            standardLaborHoursPerUnit ?? StandardLaborHoursPerUnit,
            laborConditioningFactor ?? LaborConditioningFactor);
        var productivity = CatalogItem.ValidateCrewProductivity(
            officialHoursPerUnit ?? OfficialHoursPerUnit,
            helperHoursPerUnit ?? HelperHoursPerUnit,
            defaultOfficials ?? DefaultOfficials,
            defaultHelpers ?? DefaultHelpers,
            recommendedMaxCrews ?? RecommendedMaxCrews,
            technicalLagDays ?? TechnicalLagDays,
            productivitySourceReference ?? ProductivitySourceReference);

        if (!string.IsNullOrWhiteSpace(newCode) && !string.IsNullOrWhiteSpace(parentSubChapterCode))
        {
            Code = AlphanumericCodeGenerator.ValidateItemCode(newCode, parentSubChapterCode);
        }

        if (updateSourceReferenceCode || sourceReferenceCode is not null)
        {
            SourceReferenceCode = CatalogItem.NormalizeSourceReferenceCode(sourceReferenceCode);
        }

        Name = name.Trim();
        Unit = normalizedUnit;
        Quantity = MoneyRounding.RoundQuantity(quantity);
        TechnicalDescription = technicalDescription?.Trim() ?? string.Empty;
        LaborTrade = resolvedTrade;
        if (crewComposition is not null)
        {
            CrewComposition = crewComposition.Trim();
        }

        StandardLaborHoursPerUnit = officialHoursPerUnit.HasValue || helperHoursPerUnit.HasValue
            ? CatalogItem.ResolveConsistentStandardLaborHours(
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
    }

    public decimal CalculateEffectiveLaborHoursPerUnit() =>
        MoneyRounding.RoundRate(StandardLaborHoursPerUnit * LaborConditioningFactor);

    public void ApplyCalculatedTotals(
        decimal materialsUnitCost,
        decimal laborUnitCost,
        decimal equipmentUnitCost,
        decimal subcontractUnitCost,
        decimal directUnitCost,
        decimal directTotal)
    {
        MaterialsUnitCost = MoneyRounding.RoundCurrency(materialsUnitCost);
        LaborUnitCost = MoneyRounding.RoundCurrency(laborUnitCost);
        EquipmentUnitCost = MoneyRounding.RoundCurrency(equipmentUnitCost);
        SubcontractUnitCost = MoneyRounding.RoundCurrency(subcontractUnitCost);
        DirectUnitCost = MoneyRounding.RoundCurrency(directUnitCost);
        DirectTotal = MoneyRounding.RoundCurrency(directTotal);
    }

    public decimal CalculateDirectUnitCost() =>
        MoneyRounding.RoundMoney(_resources.Sum(r => r.CalculateDirectCost()));

    public decimal CalculateDirectSubtotal() =>
        MoneyRounding.RoundMoney(Quantity * CalculateDirectUnitCost());
}
