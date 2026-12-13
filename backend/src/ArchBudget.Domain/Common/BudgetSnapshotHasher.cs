using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Domain.Common;

public static class BudgetSnapshotHasher
{
    public static string ComputeSha256(BudgetVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);

        var tree = BudgetCalculationEngine.Calculate(version);
        var itemById = tree.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .ToDictionary(i => i.ItemId);
        var lineById = itemById.Values
            .SelectMany(i => i.Lines)
            .ToDictionary(l => l.ResourceId);

        var sb = new StringBuilder();
        sb.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"VER|{version.ProjectId}|{version.VersionCode}|{version.Type}|{version.BaseCurrencyCode}|{version.SecondaryCurrencyCode}|FX:{version.AppliedExchangeRateValue:F6}|{version.AppliedExchangeRateDate:yyyy-MM-dd}|{version.AppliedExchangeRateType}|WD:{version.WorkdayHours:F4}|SAT:{version.IncludeSaturdays}|START:{version.ProjectStartDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty}"));

        foreach (var chapter in version.Chapters.OrderBy(c => c.Code, StringComparer.Ordinal))
        {
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"CH|{chapter.Code}|{chapter.Name}"));

            foreach (var sub in chapter.SubChapters.OrderBy(s => s.Code, StringComparer.Ordinal))
            {
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"SUB|{sub.Code}|{sub.Name}"));

                foreach (var item in sub.Items.OrderBy(i => i.Code, StringComparer.Ordinal))
                {
                    var calcItem = itemById[item.Id];
                    sb.AppendLine(string.Create(
                        CultureInfo.InvariantCulture,
                        $"ITM|{item.Code}|{item.SourceReferenceCode ?? string.Empty}|{item.Name}|{item.Unit}|{item.Quantity:F4}|{item.LaborTrade}|{item.StandardLaborHoursPerUnit:F6}|{item.LaborConditioningFactor:F6}|OFH:{item.OfficialHoursPerUnit:F6}|HLH:{item.HelperHoursPerUnit:F6}|DEFOF:{item.DefaultOfficials}|DEFHL:{item.DefaultHelpers}|MAXC:{item.RecommendedMaxCrews}|LAG:{item.TechnicalLagDays}|{calcItem.ItemDirectUnitCost:F2}|{calcItem.ItemDirectTotal:F2}"));

                    foreach (var res in item.Resources.OrderBy(r => r.ResourceCode, StringComparer.Ordinal))
                    {
                        var calcLine = lineById[res.Id];
                        sb.AppendLine(string.Create(
                            CultureInfo.InvariantCulture,
                            $"RES|{res.ResourceCode}|{res.ResourceType}|{res.CurrencyCode}|{res.UnitPrice:F4}|{res.Yield:F6}|{res.WastePercentage:F4}|{calcLine.LineDirectCost:F2}"));
                    }
                }
            }
        }

        foreach (var ind in version.IndirectCostItems
            .OrderBy(i => i.ApplicationOrder)
            .ThenBy(i => i.Code, StringComparer.Ordinal))
        {
            sb.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"IND|{ind.Code}|{ind.Category}|{ind.Description}|{ind.CalculationMode}|{ind.Value:F4}|{ind.ApplicationOrder}"));
        }

        if (version.ProfessionalFeeConfig is { } fee)
        {
            sb.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"FEE|{fee.FeeMode}|{fee.FeeBase}|{fee.FeeValue:F4}|{fee.PensionContributionMode}|{fee.PensionContributionValue:F4}|{fee.CollegeContributionMode}|{fee.CollegeContributionValue:F4}|{fee.ClientGlobalIndirectLabel}|{fee.ShowFeesAndContributionsInClientView}"));
        }

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(hashBytes);
    }
}
