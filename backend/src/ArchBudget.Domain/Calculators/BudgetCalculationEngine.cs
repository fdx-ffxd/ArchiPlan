using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Domain.Calculators;

public sealed record CalculatedApuLine(
    Guid ResourceId,
    Guid? SourceCatalogResourceId,
    string ResourceCode,
    ResourceType ResourceType,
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

public sealed record CalculatedItem(
    Guid ItemId,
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
    IReadOnlyList<CalculatedApuLine> Lines,
    string? SourceReferenceCode = null,
    string LaborTrade = LaborTradeCatalog.DefaultCode,
    string CrewComposition = "",
    decimal StandardLaborHoursPerUnit = 0m,
    decimal LaborConditioningFactor = CatalogItem.DefaultLaborConditioningFactor,
    decimal EffectiveLaborHoursPerUnit = 0m,
    string LaborConditioningNotes = "",
    string RequiredEquipmentNotes = "");

public sealed record CalculatedSubChapter(
    Guid SubChapterId,
    Guid ChapterId,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    decimal SubChapterDirectTotal,
    decimal SubChapterDirectTotalSecondary,
    decimal IncidencePercent,
    IReadOnlyList<CalculatedItem> Items);

public sealed record CalculatedChapter(
    Guid ChapterId,
    Guid BudgetVersionId,
    string Code,
    string Name,
    string? Description,
    int SortOrder,
    decimal ChapterDirectTotal,
    decimal ChapterDirectTotalSecondary,
    decimal IncidencePercent,
    IReadOnlyList<CalculatedSubChapter> SubChapters);

public sealed record CalculatedBudgetTree(
    Guid BudgetVersionId,
    Guid ProjectId,
    string VersionCode,
    BudgetVersionType Type,
    BudgetVersionStatus Status,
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
    IReadOnlyList<CalculatedChapter> Chapters);

public static class BudgetCalculationEngine
{
    public static decimal ConvertCurrency(
        decimal amount,
        string sourceCurrencyCode,
        string targetCurrencyCode,
        string baseCurrencyCode,
        string secondaryCurrencyCode,
        decimal appliedExchangeRateValue)
    {
        if (amount < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "El monto a convertir no puede ser negativo.");
        }

        if (appliedExchangeRateValue <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(appliedExchangeRateValue),
                appliedExchangeRateValue,
                "El tipo de cambio aplicado debe ser mayor a cero.");
        }

        var source = sourceCurrencyCode.Trim().ToUpperInvariant();
        var target = targetCurrencyCode.Trim().ToUpperInvariant();
        var primary = baseCurrencyCode.Trim().ToUpperInvariant();
        var secondary = secondaryCurrencyCode.Trim().ToUpperInvariant();

        if (string.Equals(source, target, StringComparison.Ordinal))
        {
            return MoneyRounding.RoundCurrency(amount);
        }

        if (string.Equals(source, secondary, StringComparison.Ordinal)
            && string.Equals(target, primary, StringComparison.Ordinal))
        {
            return MoneyRounding.RoundCurrency(amount * appliedExchangeRateValue);
        }

        if (string.Equals(source, primary, StringComparison.Ordinal)
            && string.Equals(target, secondary, StringComparison.Ordinal))
        {
            return MoneyRounding.Divide(amount, appliedExchangeRateValue, MoneyRounding.AmountDecimals);
        }

        throw new InvalidOperationException(
            $"No existe regla de conversión directa entre '{source}' y '{target}' para el par ({primary}/{secondary}).");
    }

    public static (decimal EffectiveQuantity, decimal LineDirectCost) CalculateApuLine(
        decimal consumptionPerUnit,
        decimal theoreticalWastePercent,
        decimal unitPriceInBaseCurrency)
    {
        if (consumptionPerUnit < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(consumptionPerUnit),
                consumptionPerUnit,
                "El consumo unitario no puede ser negativo.");
        }

        if (theoreticalWastePercent < 0m || theoreticalWastePercent > 100m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(theoreticalWastePercent),
                theoreticalWastePercent,
                "El desperdicio teórico debe estar entre 0 y 100.");
        }

        if (unitPriceInBaseCurrency < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(unitPriceInBaseCurrency),
                unitPriceInBaseCurrency,
                "El precio unitario no puede ser negativo.");
        }

        var exactEffectiveQuantity = consumptionPerUnit * (1m + (theoreticalWastePercent / 100m));
        var roundedEffectiveQuantity = MoneyRounding.RoundRate(exactEffectiveQuantity);
        var lineDirectCost = MoneyRounding.RoundMoney(roundedEffectiveQuantity * unitPriceInBaseCurrency);

        return (roundedEffectiveQuantity, lineDirectCost);
    }

    public static decimal CalculateIncidencePercent(decimal partTotal, decimal projectDirectTotal)
    {
        if (projectDirectTotal <= 0m || partTotal == 0m)
        {
            return 0.0000m;
        }

        return MoneyRounding.Divide(partTotal * 100m, projectDirectTotal, MoneyRounding.AmountDecimals);
    }

    public static CalculatedBudgetTree Calculate(
        BudgetVersion version,
        string? displayCurrencyCode = null,
        IReadOnlyDictionary<Guid, decimal>? unitPriceOverrides = null)
    {
        ArgumentNullException.ThrowIfNull(version);

        var appliedRate = version.AppliedExchangeRateValue > 0m
            ? version.AppliedExchangeRateValue
            : BudgetVersion.DefaultFallbackExchangeRate;

        var resolvedDisplayCurrency = ResolveDisplayCurrency(version, displayCurrencyCode);

        var rawChapters = new List<(
            ProjectChapter Chapter,
            decimal ChapterTotal,
            decimal ChapterTotalSecondary,
            List<(
                ProjectSubChapter SubChapter,
                decimal SubTotal,
                decimal SubTotalSecondary,
                List<(
                    ProjectItem Item,
                    decimal MatUnit,
                    decimal LabUnit,
                    decimal EqUnit,
                    decimal SubUnit,
                    decimal UnitCost,
                    decimal UnitCostSecondary,
                    decimal ItemTotal,
                    decimal ItemTotalSecondary,
                    List<CalculatedApuLine> Lines)> Items)> SubChapters)>();

        var projectDirectTotal = 0m;
        var projectMaterialsTotal = 0m;
        var projectLaborTotal = 0m;
        var projectEquipmentTotal = 0m;
        var projectSubcontractTotal = 0m;

        var projectDirectTotalSecondary = 0m;
        var projectMaterialsTotalSecondary = 0m;
        var projectLaborTotalSecondary = 0m;
        var projectEquipmentTotalSecondary = 0m;
        var projectSubcontractTotalSecondary = 0m;

        foreach (var chapter in version.Chapters
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Code, StringComparer.Ordinal))
        {
            var rawSubChapters = new List<(
                ProjectSubChapter SubChapter,
                decimal SubTotal,
                decimal SubTotalSecondary,
                List<(
                    ProjectItem Item,
                    decimal MatUnit,
                    decimal LabUnit,
                    decimal EqUnit,
                    decimal SubUnit,
                    decimal UnitCost,
                    decimal UnitCostSecondary,
                    decimal ItemTotal,
                    decimal ItemTotalSecondary,
                    List<CalculatedApuLine> Lines)> Items)>();

            var chapterDirectTotal = 0m;
            var chapterDirectTotalSecondary = 0m;

            foreach (var sub in chapter.SubChapters
                .OrderBy(s => s.SortOrder)
                .ThenBy(s => s.Code, StringComparer.Ordinal))
            {
                var rawItems = new List<(
                    ProjectItem Item,
                    decimal MatUnit,
                    decimal LabUnit,
                    decimal EqUnit,
                    decimal SubUnit,
                    decimal UnitCost,
                    decimal UnitCostSecondary,
                    decimal ItemTotal,
                    decimal ItemTotalSecondary,
                    List<CalculatedApuLine> Lines)>();

                var subChapterDirectTotal = 0m;
                var subChapterDirectTotalSecondary = 0m;

                foreach (var item in sub.Items
                    .OrderBy(i => i.SortOrder)
                    .ThenBy(i => i.Code, StringComparer.Ordinal))
                {
                    var calculatedLines = new List<CalculatedApuLine>();
                    var matUnit = 0m;
                    var labUnit = 0m;
                    var eqUnit = 0m;
                    var subUnit = 0m;

                    foreach (var res in item.Resources.OrderBy(r => r.ResourceCode, StringComparer.Ordinal))
                    {
                        var nativeUnitPrice = unitPriceOverrides is not null
                            && unitPriceOverrides.TryGetValue(res.Id, out var overriddenPrice)
                            ? overriddenPrice
                            : res.UnitPrice;

                        var unitPricePrimary = ConvertCurrency(
                            nativeUnitPrice,
                            res.CurrencyCode,
                            version.BaseCurrencyCode,
                            version.BaseCurrencyCode,
                            version.SecondaryCurrencyCode,
                            appliedRate);

                        var unitPriceSecondary = ConvertCurrency(
                            nativeUnitPrice,
                            res.CurrencyCode,
                            version.SecondaryCurrencyCode,
                            version.BaseCurrencyCode,
                            version.SecondaryCurrencyCode,
                            appliedRate);

                        var (effectiveQty, lineDirectCostPrimary) = CalculateApuLine(
                            res.Yield,
                            res.WastePercentage,
                            unitPricePrimary);

                        var (_, lineDirectCostSecondary) = CalculateApuLine(
                            res.Yield,
                            res.WastePercentage,
                            unitPriceSecondary);

                        calculatedLines.Add(new CalculatedApuLine(
                            res.Id,
                            res.SourceCatalogResourceId,
                            res.ResourceCode,
                            res.ResourceType,
                            res.ResourceName,
                            res.Unit,
                            res.CurrencyCode,
                            nativeUnitPrice,
                            unitPricePrimary,
                            unitPriceSecondary,
                            res.Yield,
                            res.WastePercentage,
                            effectiveQty,
                            lineDirectCostPrimary,
                            lineDirectCostSecondary));

                        switch (res.ResourceType)
                        {
                            case ResourceType.Material:
                                matUnit += lineDirectCostPrimary;
                                break;
                            case ResourceType.Labor:
                                labUnit += lineDirectCostPrimary;
                                break;
                            case ResourceType.Equipment:
                                eqUnit += lineDirectCostPrimary;
                                break;
                            case ResourceType.Subcontract:
                                subUnit += lineDirectCostPrimary;
                                break;
                        }
                    }

                    matUnit = MoneyRounding.RoundMoney(matUnit);
                    labUnit = MoneyRounding.RoundMoney(labUnit);
                    eqUnit = MoneyRounding.RoundMoney(eqUnit);
                    subUnit = MoneyRounding.RoundMoney(subUnit);

                    var itemDirectUnitCost = MoneyRounding.RoundMoney(matUnit + labUnit + eqUnit + subUnit);
                    var itemDirectUnitCostSecondary = MoneyRounding.RoundMoney(ConvertCurrency(
                        itemDirectUnitCost,
                        version.BaseCurrencyCode,
                        version.SecondaryCurrencyCode,
                        version.BaseCurrencyCode,
                        version.SecondaryCurrencyCode,
                        appliedRate));

                    var itemDirectTotal = MoneyRounding.RoundMoney(item.Quantity * itemDirectUnitCost);
                    var itemDirectTotalSecondary = MoneyRounding.RoundMoney(ConvertCurrency(
                        itemDirectTotal,
                        version.BaseCurrencyCode,
                        version.SecondaryCurrencyCode,
                        version.BaseCurrencyCode,
                        version.SecondaryCurrencyCode,
                        appliedRate));

                    var (matTotal, labTotal, eqTotal, subTotalCat) = SplitItemTotalByCategory(
                        item.Quantity, matUnit, labUnit, eqUnit, subUnit, itemDirectTotal);
                    var (matTotalSec, labTotalSec, eqTotalSec, subTotalCatSec) = ConvertAndReconcileSecondaryCategories(
                        matTotal,
                        labTotal,
                        eqTotal,
                        subTotalCat,
                        itemDirectTotalSecondary,
                        version.BaseCurrencyCode,
                        version.SecondaryCurrencyCode,
                        appliedRate);

                    projectMaterialsTotal += matTotal;
                    projectLaborTotal += labTotal;
                    projectEquipmentTotal += eqTotal;
                    projectSubcontractTotal += subTotalCat;

                    projectMaterialsTotalSecondary += matTotalSec;
                    projectLaborTotalSecondary += labTotalSec;
                    projectEquipmentTotalSecondary += eqTotalSec;
                    projectSubcontractTotalSecondary += subTotalCatSec;

                    subChapterDirectTotal += itemDirectTotal;
                    subChapterDirectTotalSecondary += itemDirectTotalSecondary;

                    rawItems.Add((
                        item,
                        matUnit,
                        labUnit,
                        eqUnit,
                        subUnit,
                        itemDirectUnitCost,
                        itemDirectUnitCostSecondary,
                        itemDirectTotal,
                        itemDirectTotalSecondary,
                        calculatedLines));
                }

                subChapterDirectTotal = MoneyRounding.RoundMoney(subChapterDirectTotal);
                subChapterDirectTotalSecondary = MoneyRounding.RoundMoney(subChapterDirectTotalSecondary);
                chapterDirectTotal += subChapterDirectTotal;
                chapterDirectTotalSecondary += subChapterDirectTotalSecondary;
                rawSubChapters.Add((sub, subChapterDirectTotal, subChapterDirectTotalSecondary, rawItems));
            }

            chapterDirectTotal = MoneyRounding.RoundMoney(chapterDirectTotal);
            chapterDirectTotalSecondary = MoneyRounding.RoundMoney(chapterDirectTotalSecondary);
            projectDirectTotal += chapterDirectTotal;
            projectDirectTotalSecondary += chapterDirectTotalSecondary;
            rawChapters.Add((chapter, chapterDirectTotal, chapterDirectTotalSecondary, rawSubChapters));
        }

        projectDirectTotal = MoneyRounding.RoundMoney(projectDirectTotal);
        projectMaterialsTotal = MoneyRounding.RoundMoney(projectMaterialsTotal);
        projectLaborTotal = MoneyRounding.RoundMoney(projectLaborTotal);
        projectEquipmentTotal = MoneyRounding.RoundMoney(projectEquipmentTotal);
        projectSubcontractTotal = MoneyRounding.RoundMoney(projectSubcontractTotal);

        projectDirectTotalSecondary = MoneyRounding.RoundMoney(projectDirectTotalSecondary);
        projectMaterialsTotalSecondary = MoneyRounding.RoundMoney(projectMaterialsTotalSecondary);
        projectLaborTotalSecondary = MoneyRounding.RoundMoney(projectLaborTotalSecondary);
        projectEquipmentTotalSecondary = MoneyRounding.RoundMoney(projectEquipmentTotalSecondary);
        projectSubcontractTotalSecondary = MoneyRounding.RoundMoney(projectSubcontractTotalSecondary);

        var calculatedChapters = rawChapters.Select(ch =>
            new CalculatedChapter(
                ch.Chapter.Id,
                ch.Chapter.BudgetVersionId,
                ch.Chapter.Code,
                ch.Chapter.Name,
                ch.Chapter.Description,
                ch.Chapter.SortOrder,
                ch.ChapterTotal,
                ch.ChapterTotalSecondary,
                CalculateIncidencePercent(ch.ChapterTotal, projectDirectTotal),
                ch.SubChapters.Select(sub =>
                    new CalculatedSubChapter(
                        sub.SubChapter.Id,
                        sub.SubChapter.ProjectChapterId,
                        sub.SubChapter.Code,
                        sub.SubChapter.Name,
                        sub.SubChapter.Description,
                        sub.SubChapter.SortOrder,
                        sub.SubTotal,
                        sub.SubTotalSecondary,
                        CalculateIncidencePercent(sub.SubTotal, projectDirectTotal),
                        sub.Items.Select(itm =>
                            new CalculatedItem(
                                itm.Item.Id,
                                itm.Item.ProjectSubChapterId,
                                itm.Item.SourceCatalogItemId,
                                itm.Item.Code,
                                itm.Item.Name,
                                itm.Item.Unit,
                                itm.Item.Quantity,
                                itm.Item.TechnicalDescription,
                                itm.Item.SortOrder,
                                itm.MatUnit,
                                itm.LabUnit,
                                itm.EqUnit,
                                itm.SubUnit,
                                itm.UnitCost,
                                itm.UnitCostSecondary,
                                itm.ItemTotal,
                                itm.ItemTotalSecondary,
                                CalculateIncidencePercent(itm.ItemTotal, projectDirectTotal),
                                itm.Lines,
                                itm.Item.SourceReferenceCode,
                                itm.Item.LaborTrade,
                                itm.Item.CrewComposition,
                                itm.Item.StandardLaborHoursPerUnit,
                                itm.Item.LaborConditioningFactor,
                                itm.Item.EffectiveLaborHoursPerUnit,
                                itm.Item.LaborConditioningNotes,
                                itm.Item.RequiredEquipmentNotes)).ToList())).ToList())).ToList();

        return new CalculatedBudgetTree(
            version.Id,
            version.ProjectId,
            version.VersionCode,
            version.Type,
            version.Status,
            version.BaseCurrencyCode,
            version.SecondaryCurrencyCode,
            resolvedDisplayCurrency,
            version.ExchangeRateId,
            appliedRate,
            version.AppliedExchangeRateDate,
            version.AppliedExchangeRateType,
            version.AppliedExchangeRateSourceNote,
            projectMaterialsTotal,
            projectLaborTotal,
            projectEquipmentTotal,
            projectSubcontractTotal,
            projectDirectTotal,
            projectDirectTotal,
            projectDirectTotalSecondary,
            projectMaterialsTotalSecondary,
            projectLaborTotalSecondary,
            projectEquipmentTotalSecondary,
            projectSubcontractTotalSecondary,
            calculatedChapters);
    }

    /// <summary>
    /// Reparte el total redondeado del ítem entre las 4 categorías (MAT/MO/EQ/SC) garantizando que
    /// la suma de categorías coincida exactamente con el total del ítem (residuo a la categoría mayor).
    /// </summary>
    private static (decimal Mat, decimal Lab, decimal Eq, decimal Sub) SplitItemTotalByCategory(
        decimal quantity,
        decimal matUnit,
        decimal labUnit,
        decimal eqUnit,
        decimal subUnit,
        decimal itemTotal)
    {
        var parts = new[]
        {
            MoneyRounding.RoundMoney(quantity * matUnit),
            MoneyRounding.RoundMoney(quantity * labUnit),
            MoneyRounding.RoundMoney(quantity * eqUnit),
            MoneyRounding.RoundMoney(quantity * subUnit),
        };

        var residual = itemTotal - parts.Sum();
        if (residual != 0m)
        {
            var largestIndex = 0;
            for (var i = 1; i < parts.Length; i++)
            {
                if (parts[i] > parts[largestIndex])
                {
                    largestIndex = i;
                }
            }

            parts[largestIndex] += residual;
        }

        return (parts[0], parts[1], parts[2], parts[3]);
    }

    private static (decimal Mat, decimal Lab, decimal Eq, decimal Sub) ConvertAndReconcileSecondaryCategories(
        decimal matPrimary,
        decimal labPrimary,
        decimal eqPrimary,
        decimal subPrimary,
        decimal itemTotalSecondary,
        string baseCurrencyCode,
        string secondaryCurrencyCode,
        decimal appliedRate)
    {
        var parts = new[]
        {
            MoneyRounding.RoundMoney(ConvertCurrency(matPrimary, baseCurrencyCode, secondaryCurrencyCode, baseCurrencyCode, secondaryCurrencyCode, appliedRate)),
            MoneyRounding.RoundMoney(ConvertCurrency(labPrimary, baseCurrencyCode, secondaryCurrencyCode, baseCurrencyCode, secondaryCurrencyCode, appliedRate)),
            MoneyRounding.RoundMoney(ConvertCurrency(eqPrimary, baseCurrencyCode, secondaryCurrencyCode, baseCurrencyCode, secondaryCurrencyCode, appliedRate)),
            MoneyRounding.RoundMoney(ConvertCurrency(subPrimary, baseCurrencyCode, secondaryCurrencyCode, baseCurrencyCode, secondaryCurrencyCode, appliedRate)),
        };

        var residual = itemTotalSecondary - parts.Sum();
        if (residual != 0m)
        {
            var largestIndex = 0;
            for (var i = 1; i < parts.Length; i++)
            {
                if (parts[i] > parts[largestIndex])
                {
                    largestIndex = i;
                }
            }

            parts[largestIndex] += residual;
        }

        return (parts[0], parts[1], parts[2], parts[3]);
    }

    public static CalculatedBudgetTree RecalculateAndApply(BudgetVersion version)
    {
        var calculated = Calculate(version);

        version.ApplyCalculatedTotals(
            calculated.MaterialsDirectTotal,
            calculated.LaborDirectTotal,
            calculated.EquipmentDirectTotal,
            calculated.SubcontractDirectTotal,
            calculated.TotalPrimaryCurrency,
            calculated.TotalSecondaryCurrency);

        var chaptersById = version.Chapters.ToDictionary(c => c.Id);
        foreach (var calcChapter in calculated.Chapters)
        {
            var chapter = chaptersById[calcChapter.ChapterId];
            chapter.ApplyCalculatedTotal(calcChapter.ChapterDirectTotal);

            var subsById = chapter.SubChapters.ToDictionary(s => s.Id);
            foreach (var calcSub in calcChapter.SubChapters)
            {
                var sub = subsById[calcSub.SubChapterId];
                sub.ApplyCalculatedTotal(calcSub.SubChapterDirectTotal);

                var itemsById = sub.Items.ToDictionary(i => i.Id);
                foreach (var calcItem in calcSub.Items)
                {
                    var item = itemsById[calcItem.ItemId];
                    item.ApplyCalculatedTotals(
                        calcItem.MaterialsUnitCost,
                        calcItem.LaborUnitCost,
                        calcItem.EquipmentUnitCost,
                        calcItem.SubcontractUnitCost,
                        calcItem.ItemDirectUnitCost,
                        calcItem.ItemDirectTotal);

                    var linesById = item.Resources.ToDictionary(r => r.Id);
                    foreach (var calcLine in calcItem.Lines)
                    {
                        linesById[calcLine.ResourceId].ApplyCalculatedValues(
                            calcLine.EffectiveQuantity,
                            calcLine.LineDirectCost);
                    }
                }
            }
        }

        return calculated;
    }

    private static string ResolveDisplayCurrency(BudgetVersion version, string? requested)
    {
        if (string.IsNullOrWhiteSpace(requested))
        {
            return version.BaseCurrencyCode;
        }

        var normalized = requested.Trim().ToUpperInvariant();
        if (string.Equals(normalized, version.BaseCurrencyCode, StringComparison.Ordinal)
            || string.Equals(normalized, version.SecondaryCurrencyCode, StringComparison.Ordinal))
        {
            return normalized;
        }

        throw new ArgumentException(
            $"La moneda de visualización '{requested}' no coincide con las monedas de la versión ({version.BaseCurrencyCode} / {version.SecondaryCurrencyCode}).",
            nameof(requested));
    }
}
