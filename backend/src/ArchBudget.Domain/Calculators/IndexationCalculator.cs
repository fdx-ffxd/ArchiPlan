using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Domain.Calculators;

public enum IndexationTargetScope
{
    AllLocalCurrency = 1,
    LaborOnly = 2,
    MaterialsOnly = 3
}

public sealed record IndexationLinePreview(
    Guid ItemId,
    string ItemCode,
    Guid ResourceId,
    string ResourceCode,
    ResourceType ResourceType,
    string ResourceName,
    string CurrencyCode,
    decimal OldUnitPrice,
    decimal NewUnitPrice,
    decimal PriceDelta);

public sealed record IndexationExecutionSummary(
    PriceIndexType IndexType,
    string BasePeriodCode,
    decimal BaseIndexValue,
    string TargetPeriodCode,
    decimal TargetIndexValue,
    decimal Factor,
    IndexationTargetScope TargetScope,
    bool Applied,
    int AffectedResourcesCount,
    int SkippedResourcesCount,
    decimal OldDirectTotalPrimary,
    decimal NewDirectTotalPrimary,
    decimal OldDirectTotalSecondary,
    decimal NewDirectTotalSecondary,
    decimal DeltaPrimary,
    decimal DeltaPercent,
    IReadOnlyList<IndexationLinePreview> Changes);

public static class IndexationCalculator
{
    public static decimal CalculateFactor(decimal baseIndexValue, decimal targetIndexValue)
    {
        if (baseIndexValue <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(baseIndexValue),
                baseIndexValue,
                "El índice del período base debe ser mayor a cero.");
        }

        if (targetIndexValue <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetIndexValue),
                targetIndexValue,
                "El índice del período destino debe ser mayor a cero.");
        }

        return MoneyRounding.Divide(targetIndexValue, baseIndexValue, MoneyRounding.RateDecimals);
    }

    public static decimal ApplyFactorToPrice(decimal currentUnitPrice, decimal factor)
    {
        if (currentUnitPrice < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(currentUnitPrice),
                currentUnitPrice,
                "El precio unitario no puede ser negativo.");
        }

        if (factor <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(factor),
                factor,
                "El coeficiente de actualización debe ser mayor a cero.");
        }

        return MoneyRounding.RoundCurrency(currentUnitPrice * factor);
    }

    public static decimal CalculateMonthlyVariationPercent(decimal previousIndexValue, decimal currentIndexValue)
    {
        if (previousIndexValue <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(previousIndexValue),
                previousIndexValue,
                "El índice del período anterior debe ser mayor a cero.");
        }

        if (currentIndexValue <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(currentIndexValue),
                currentIndexValue,
                "El índice del período actual debe ser mayor a cero.");
        }

        return MoneyRounding.Divide(
            (currentIndexValue - previousIndexValue) * 100m,
            previousIndexValue,
            MoneyRounding.AmountDecimals);
    }

    public static IndexationTargetScope ParseTargetScope(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return IndexationTargetScope.AllLocalCurrency;
        }

        return raw.Trim().ToUpperInvariant() switch
        {
            "ALL_LOCAL" or "ALLLOCALCURRENCY" => IndexationTargetScope.AllLocalCurrency,
            "LABOR_ONLY" or "LABORONLY" => IndexationTargetScope.LaborOnly,
            "MATERIALS_ONLY" or "MATERIALSONLY" => IndexationTargetScope.MaterialsOnly,
            _ => throw new ArgumentException(
                $"Alcance de actualización no válido: '{raw}'. Use ALL_LOCAL, LABOR_ONLY o MATERIALS_ONLY.",
                nameof(raw))
        };
    }

    public static string ToScopeCode(IndexationTargetScope scope) => scope switch
    {
        IndexationTargetScope.AllLocalCurrency => "ALL_LOCAL",
        IndexationTargetScope.LaborOnly => "LABOR_ONLY",
        IndexationTargetScope.MaterialsOnly => "MATERIALS_ONLY",
        _ => "ALL_LOCAL"
    };

    public static IndexationExecutionSummary EvaluateOrApply(
        BudgetVersion version,
        PriceIndexRecord basePeriod,
        PriceIndexRecord targetPeriod,
        IndexationTargetScope targetScope,
        bool apply)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(basePeriod);
        ArgumentNullException.ThrowIfNull(targetPeriod);

        if (basePeriod.IndexType != targetPeriod.IndexType)
        {
            throw new InvalidOperationException(
                "El período base y el período destino deben pertenecer al mismo tipo de índice (IPC o ICC).");
        }

        if (apply)
        {
            version.EnsureMutable();
        }

        var factor = CalculateFactor(basePeriod.IndexValue, targetPeriod.IndexValue);
        var beforeTree = BudgetCalculationEngine.Calculate(version);

        var changes = new List<IndexationLinePreview>();
        var priceOverrides = new Dictionary<Guid, decimal>();
        var skippedCount = 0;

        foreach (var chapter in version.Chapters.OrderBy(c => c.SortOrder).ThenBy(c => c.Code, StringComparer.Ordinal))
        {
            foreach (var sub in chapter.SubChapters.OrderBy(s => s.SortOrder).ThenBy(s => s.Code, StringComparer.Ordinal))
            {
                foreach (var item in sub.Items.OrderBy(i => i.SortOrder).ThenBy(i => i.Code, StringComparer.Ordinal))
                {
                    foreach (var resource in item.Resources.OrderBy(r => r.ResourceCode, StringComparer.Ordinal))
                    {
                        if (!MatchesScope(resource, version.BaseCurrencyCode, targetScope))
                        {
                            skippedCount++;
                            continue;
                        }

                        var newUnitPrice = ApplyFactorToPrice(resource.UnitPrice, factor);
                        var delta = MoneyRounding.RoundCurrency(newUnitPrice - resource.UnitPrice);

                        priceOverrides[resource.Id] = newUnitPrice;
                        changes.Add(new IndexationLinePreview(
                            item.Id,
                            item.Code,
                            resource.Id,
                            resource.ResourceCode,
                            resource.ResourceType,
                            resource.ResourceName,
                            resource.CurrencyCode,
                            resource.UnitPrice,
                            newUnitPrice,
                            delta));

                        if (apply)
                        {
                            resource.UpdateUnitPrice(newUnitPrice);
                        }
                    }
                }
            }
        }

        var afterTree = apply
            ? BudgetCalculationEngine.RecalculateAndApply(version)
            : BudgetCalculationEngine.Calculate(version, unitPriceOverrides: priceOverrides);

        var deltaPrimary = MoneyRounding.RoundCurrency(afterTree.TotalPrimaryCurrency - beforeTree.TotalPrimaryCurrency);
        var deltaPercent = beforeTree.TotalPrimaryCurrency > 0m
            ? MoneyRounding.Divide(deltaPrimary * 100m, beforeTree.TotalPrimaryCurrency, MoneyRounding.AmountDecimals)
            : 0.0000m;

        return new IndexationExecutionSummary(
            basePeriod.IndexType,
            basePeriod.PeriodCode,
            basePeriod.IndexValue,
            targetPeriod.PeriodCode,
            targetPeriod.IndexValue,
            factor,
            targetScope,
            apply,
            changes.Count,
            skippedCount,
            beforeTree.TotalPrimaryCurrency,
            afterTree.TotalPrimaryCurrency,
            beforeTree.TotalSecondaryCurrency,
            afterTree.TotalSecondaryCurrency,
            deltaPrimary,
            deltaPercent,
            changes);
    }

    private static bool MatchesScope(ProjectItemResource resource, string localCurrencyCode, IndexationTargetScope scope)
    {
        if (!string.Equals(resource.CurrencyCode, localCurrencyCode, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return scope switch
        {
            IndexationTargetScope.AllLocalCurrency => true,
            IndexationTargetScope.LaborOnly => resource.ResourceType == ResourceType.Labor,
            IndexationTargetScope.MaterialsOnly => resource.ResourceType == ResourceType.Material,
            _ => false
        };
    }
}
