using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Domain.Calculators;

public sealed record ExplodedResourceParticipation(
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

public sealed record ExplodedResourceEntry(
    string ResourceCode,
    ResourceType ResourceType,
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
    IReadOnlyList<ExplodedResourceParticipation> Participations);

public sealed record ResourceExplosionResult(
    Guid BudgetVersionId,
    Guid ProjectId,
    string VersionCode,
    BudgetVersionStatus Status,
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
    IReadOnlyList<ExplodedResourceEntry> Resources);

public static class ResourceExplosionEngine
{
    public static ResourceExplosionResult Explode(
        BudgetVersion version,
        ResourceType? filterType = null)
    {
        ArgumentNullException.ThrowIfNull(version);

        var tree = BudgetCalculationEngine.Calculate(version);

        var buckets = new Dictionary<string, (
            ResourceType ResourceType,
            string ResourceName,
            string Unit,
            List<ExplodedResourceParticipation> Participations)>(StringComparer.Ordinal);

        foreach (var chapter in tree.Chapters)
        {
            foreach (var sub in chapter.SubChapters)
            {
                foreach (var item in sub.Items)
                {
                    if (item.Lines.Count == 0)
                    {
                        continue;
                    }

                    // Build per-line reconciled costs for this item so SUM(line.CostBase) == item.ItemDirectTotal EXACTLY
                    var rawParticipations = new List<(
                        CalculatedApuLine Line,
                        decimal NetQty,
                        decimal WasteQty,
                        decimal GrossQty,
                        decimal CostBase,
                        decimal CostSec)>(item.Lines.Count);

                    foreach (var line in item.Lines)
                    {
                        var exactNet = item.TakeoffQuantity * line.ConsumptionPerUnit;
                        var exactGross = exactNet * (1m + (line.TheoreticalWastePercent / 100m));

                        var netQty = MoneyRounding.RoundQuantity(exactNet);
                        var grossQty = MoneyRounding.RoundQuantity(exactGross);
                        var wasteQty = MoneyRounding.RoundQuantity(grossQty - netQty);

                        var costBase = MoneyRounding.RoundMoney(item.TakeoffQuantity * line.LineDirectCost);
                        var costSec = MoneyRounding.RoundMoney(item.TakeoffQuantity * line.LineDirectCostSecondary);

                        rawParticipations.Add((line, netQty, wasteQty, grossQty, costBase, costSec));
                    }

                    var sumBase = MoneyRounding.RoundMoney(rawParticipations.Sum(p => p.CostBase));
                    var residualBase = MoneyRounding.RoundMoney(item.ItemDirectTotal - sumBase);

                    var sumSec = MoneyRounding.RoundMoney(rawParticipations.Sum(p => p.CostSec));
                    var residualSec = MoneyRounding.RoundMoney(item.ItemDirectTotalSecondary - sumSec);

                    var reconcileIdx = 0;
                    if (residualBase != 0m || residualSec != 0m)
                    {
                        reconcileIdx = Enumerable.Range(0, rawParticipations.Count)
                            .OrderByDescending(idx => rawParticipations[idx].CostBase)
                            .ThenBy(idx => rawParticipations[idx].Line.ResourceCode, StringComparer.Ordinal)
                            .First();
                    }

                    for (var idx = 0; idx < rawParticipations.Count; idx++)
                    {
                        var p = rawParticipations[idx];
                        var finalCostBase = idx == reconcileIdx
                            ? MoneyRounding.RoundMoney(p.CostBase + residualBase)
                            : p.CostBase;
                        var finalCostSec = idx == reconcileIdx
                            ? MoneyRounding.RoundMoney(p.CostSec + residualSec)
                            : p.CostSec;

                        if (!buckets.TryGetValue(p.Line.ResourceCode, out var bucket))
                        {
                            bucket = (p.Line.ResourceType, p.Line.ResourceName, p.Line.Unit, []);
                            buckets[p.Line.ResourceCode] = bucket;
                        }

                        bucket.Participations.Add(new ExplodedResourceParticipation(
                            item.ItemId,
                            item.Code,
                            item.Name,
                            item.Unit,
                            item.TakeoffQuantity,
                            p.Line.ConsumptionPerUnit,
                            p.Line.TheoreticalWastePercent,
                            p.NetQty,
                            p.WasteQty,
                            p.GrossQty,
                            p.Line.CurrencyCode,
                            p.Line.NativeUnitPrice,
                            p.Line.UnitPriceInBaseCurrency,
                            finalCostBase,
                            finalCostSec));
                    }
                }
            }
        }

        // Compute category totals across ALL resources (before optional filter)
        var allEntriesRaw = buckets
            .Select(kvp =>
            {
                var code = kvp.Key;
                var b = kvp.Value;
                var netQty = MoneyRounding.RoundQuantity(b.Participations.Sum(p => p.NetQuantity));
                var grossQty = MoneyRounding.RoundQuantity(b.Participations.Sum(p => p.GrossQuantity));
                var wasteQty = MoneyRounding.RoundQuantity(grossQty - netQty);
                var totalBase = MoneyRounding.RoundMoney(b.Participations.Sum(p => p.CostBase));
                var totalSec = MoneyRounding.RoundMoney(b.Participations.Sum(p => p.CostSecondary));
                var weightedUnitPrice = grossQty > 0m
                    ? MoneyRounding.Divide(totalBase, grossQty, MoneyRounding.AmountDecimals)
                    : (b.Participations.FirstOrDefault()?.UnitPriceInBaseCurrency ?? 0.0000m);

                return (
                    ResourceCode: code,
                    b.ResourceType,
                    b.ResourceName,
                    b.Unit,
                    NetQuantity: netQty,
                    WasteQuantity: wasteQty,
                    GrossQuantity: grossQty,
                    WeightedUnitPriceBase: weightedUnitPrice,
                    TotalCostBase: totalBase,
                    TotalCostSecondary: totalSec,
                    Participations: (IReadOnlyList<ExplodedResourceParticipation>)b.Participations
                        .OrderBy(p => p.ItemCode, StringComparer.Ordinal)
                        .ToList());
            })
            .OrderByDescending(e => e.TotalCostBase)
            .ThenBy(e => e.ResourceCode, StringComparer.Ordinal)
            .ToList();

        var materialsBase = MoneyRounding.RoundMoney(
            allEntriesRaw.Where(e => e.ResourceType == ResourceType.Material).Sum(e => e.TotalCostBase));
        var materialsSec = MoneyRounding.RoundMoney(
            allEntriesRaw.Where(e => e.ResourceType == ResourceType.Material).Sum(e => e.TotalCostSecondary));

        var laborBase = MoneyRounding.RoundMoney(
            allEntriesRaw.Where(e => e.ResourceType == ResourceType.Labor).Sum(e => e.TotalCostBase));
        var laborSec = MoneyRounding.RoundMoney(
            allEntriesRaw.Where(e => e.ResourceType == ResourceType.Labor).Sum(e => e.TotalCostSecondary));
        var laborQty = MoneyRounding.RoundQuantity(
            allEntriesRaw.Where(e => e.ResourceType == ResourceType.Labor).Sum(e => e.GrossQuantity));

        var equipmentBase = MoneyRounding.RoundMoney(
            allEntriesRaw.Where(e => e.ResourceType == ResourceType.Equipment).Sum(e => e.TotalCostBase));
        var equipmentSec = MoneyRounding.RoundMoney(
            allEntriesRaw.Where(e => e.ResourceType == ResourceType.Equipment).Sum(e => e.TotalCostSecondary));

        var subcontractBase = MoneyRounding.RoundMoney(
            allEntriesRaw.Where(e => e.ResourceType == ResourceType.Subcontract).Sum(e => e.TotalCostBase));
        var subcontractSec = MoneyRounding.RoundMoney(
            allEntriesRaw.Where(e => e.ResourceType == ResourceType.Subcontract).Sum(e => e.TotalCostSecondary));

        // Pareto / ABC classification calculated over full direct total
        var allEntriesWithPareto = new List<ExplodedResourceEntry>(allEntriesRaw.Count);
        var cumulativeIncidence = 0.0000m;
        for (var idx = 0; idx < allEntriesRaw.Count; idx++)
        {
            var e = allEntriesRaw[idx];
            var incidence = BudgetCalculationEngine.CalculateIncidencePercent(e.TotalCostBase, tree.TotalPrimaryCurrency);
            var previousCumulative = cumulativeIncidence;
            cumulativeIncidence = MoneyRounding.RoundPercentage(Math.Min(100.0000m, cumulativeIncidence + incidence));

            var abcClass = idx == 0 || previousCumulative < 80.0000m
                ? "A"
                : previousCumulative < 95.0000m
                    ? "B"
                    : "C";

            allEntriesWithPareto.Add(new ExplodedResourceEntry(
                e.ResourceCode,
                e.ResourceType,
                e.ResourceName,
                e.Unit,
                e.NetQuantity,
                e.WasteQuantity,
                e.GrossQuantity,
                e.WeightedUnitPriceBase,
                e.TotalCostBase,
                e.TotalCostSecondary,
                incidence,
                cumulativeIncidence,
                abcClass,
                e.Participations));
        }

        var visibleResources = filterType.HasValue
            ? allEntriesWithPareto.Where(r => r.ResourceType == filterType.Value).ToList()
            : allEntriesWithPareto;

        var explodedBase = MoneyRounding.RoundMoney(visibleResources.Sum(r => r.TotalCostBase));
        var explodedSec = MoneyRounding.RoundMoney(visibleResources.Sum(r => r.TotalCostSecondary));

        return new ResourceExplosionResult(
            tree.BudgetVersionId,
            tree.ProjectId,
            tree.VersionCode,
            tree.Status,
            tree.BaseCurrencyCode,
            tree.SecondaryCurrencyCode,
            tree.AppliedExchangeRateValue,
            tree.AppliedExchangeRateDate,
            tree.AppliedExchangeRateType,
            materialsBase,
            materialsSec,
            laborBase,
            laborSec,
            laborQty,
            equipmentBase,
            equipmentSec,
            subcontractBase,
            subcontractSec,
            tree.TotalPrimaryCurrency,
            tree.TotalSecondaryCurrency,
            explodedBase,
            explodedSec,
            visibleResources);
    }

    public static ResourceType? ParseResourceTypeFilter(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || string.Equals(raw.Trim(), "ALL", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return raw.Trim().ToUpperInvariant() switch
        {
            "MAT" or "MATERIAL" => ResourceType.Material,
            "MO" or "LABOR" => ResourceType.Labor,
            "EQ" or "EQUIPMENT" => ResourceType.Equipment,
            "SC" or "SUBCONTRACT" => ResourceType.Subcontract,
            _ => throw new ArgumentException(
                $"Filtro de tipo de insumo no válido: '{raw}'. Use MAT, MO, EQ o SC.",
                nameof(raw))
        };
    }
}
