using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Domain.Calculators;

public sealed record CertifiableItemSpec(
    Guid ProjectItemId,
    string ItemCode,
    string ItemName,
    string Unit,
    string SourceVersionCode,
    decimal ContractQuantity,
    decimal UnitPriceSnapshot,
    decimal PreviousCertifiedQuantity,
    decimal RemainingQuantity);

public sealed record CertificateLineRequestSpec(
    Guid ProjectItemId,
    decimal CurrentPeriodQuantity);

public static class WorkCertificateCalculator
{
    public static IReadOnlyList<CertifiableItemSpec> BuildCertifiableItems(
        BudgetVersion baseVersion,
        IReadOnlyList<BudgetVersion> approvedAdditionals,
        IReadOnlyList<WorkCertificate> previousIssuedCertificates)
    {
        ArgumentNullException.ThrowIfNull(baseVersion);
        ArgumentNullException.ThrowIfNull(approvedAdditionals);
        ArgumentNullException.ThrowIfNull(previousIssuedCertificates);

        EnsureVersionCertifiable(baseVersion);

        var previousQtyByItem = previousIssuedCertificates
            .Where(c => c.Status == WorkCertificateStatus.Issued)
            .SelectMany(c => c.Lines)
            .GroupBy(l => l.ProjectItemId)
            .ToDictionary(g => g.Key, g => MoneyRounding.RoundQuantity(g.Sum(x => x.CurrentPeriodQuantity)));

        var versions = new List<BudgetVersion> { baseVersion };
        versions.AddRange(approvedAdditionals.Where(v =>
            v.Type == BudgetVersionType.Additional
            && v.BaseVersionId == baseVersion.Id
            && (v.Status == BudgetVersionStatus.Issued || v.Status == BudgetVersionStatus.Frozen)));

        var specs = new List<CertifiableItemSpec>();

        foreach (var version in versions)
        {
            var tree = BudgetCalculationEngine.Calculate(version);
            foreach (var ch in tree.Chapters)
            {
                foreach (var sub in ch.SubChapters)
                {
                    foreach (var item in sub.Items)
                    {
                        if (item.TakeoffQuantity <= 0m)
                        {
                            continue;
                        }

                        var prevQty = previousQtyByItem.GetValueOrDefault(item.ItemId, 0.0000m);
                        var remaining = MoneyRounding.RoundQuantity(Math.Max(0m, item.TakeoffQuantity - prevQty));

                        specs.Add(new CertifiableItemSpec(
                            item.ItemId,
                            item.Code,
                            item.Name,
                            item.Unit,
                            version.VersionCode,
                            item.TakeoffQuantity,
                            item.ItemDirectUnitCost,
                            prevQty,
                            remaining));
                    }
                }
            }
        }

        return specs;
    }

    public static IReadOnlyList<WorkCertificateLine> CalculateAndApply(
        WorkCertificate certificate,
        BudgetVersion baseVersion,
        IReadOnlyList<BudgetVersion> approvedAdditionals,
        IReadOnlyList<WorkCertificate> previousIssuedCertificates,
        IReadOnlyList<CertificateLineRequestSpec> requestedLines)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(baseVersion);
        ArgumentNullException.ThrowIfNull(approvedAdditionals);
        ArgumentNullException.ThrowIfNull(previousIssuedCertificates);
        ArgumentNullException.ThrowIfNull(requestedLines);

        EnsureVersionCertifiable(baseVersion);

        if (requestedLines.Count == 0)
        {
            throw new ArgumentException("Debe seleccionar al menos un ítem para certificar.", nameof(requestedLines));
        }

        var certifiable = BuildCertifiableItems(baseVersion, approvedAdditionals, previousIssuedCertificates);
        var specsById = certifiable.ToDictionary(x => x.ProjectItemId);

        var seenIds = new HashSet<Guid>();
        var builtLines = new List<WorkCertificateLine>(requestedLines.Count);

        foreach (var req in requestedLines)
        {
            if (!seenIds.Add(req.ProjectItemId))
            {
                throw new ArgumentException("No se puede incluir el mismo ítem duplicado en el certificado.", nameof(requestedLines));
            }

            if (!specsById.TryGetValue(req.ProjectItemId, out var spec))
            {
                throw new InvalidOperationException(
                    $"El ítem {req.ProjectItemId} no pertenece a la versión certificable {baseVersion.VersionCode} ni a sus adicionales aprobados.");
            }

            var line = WorkCertificateLine.Create(
                certificate.TenantId!.Value,
                certificate.Id,
                spec.ProjectItemId,
                spec.ItemCode,
                spec.ItemName,
                spec.Unit,
                spec.SourceVersionCode,
                spec.ContractQuantity,
                spec.UnitPriceSnapshot,
                spec.PreviousCertifiedQuantity,
                req.CurrentPeriodQuantity);

            builtLines.Add(line);
        }

        builtLines = builtLines
            .OrderBy(l => l.SourceVersionCode, StringComparer.Ordinal)
            .ThenBy(l => l.ItemCode, StringComparer.Ordinal)
            .ToList();

        certificate.ReplaceLines(builtLines);

        var directCurrent = MoneyRounding.RoundMoney(builtLines.Sum(l => l.CurrentPeriodAmount));

        // Total contract direct value & total accumulated direct value across ALL certifiable items
        var totalContractDirect = MoneyRounding.RoundMoney(
            certifiable.Sum(s => MoneyRounding.RoundMoney(s.ContractQuantity * s.UnitPriceSnapshot)));

        var previousAccumulatedAll = MoneyRounding.RoundMoney(
            certifiable.Sum(s => MoneyRounding.RoundMoney(s.PreviousCertifiedQuantity * s.UnitPriceSnapshot)));
        var directAccumulatedAll = MoneyRounding.RoundMoney(previousAccumulatedAll + directCurrent);

        var baseFinancials = IndirectAndFeeCalculationEngine.Calculate(baseVersion);
        var additionalIndirects = approvedAdditionals
            .Where(v => v.Type == BudgetVersionType.Additional
                && v.BaseVersionId == baseVersion.Id
                && (v.Status == BudgetVersionStatus.Issued || v.Status == BudgetVersionStatus.Frozen))
            .Select(v => IndirectAndFeeCalculationEngine.Calculate(v))
            .ToList();

        var totalContractIndirects = MoneyRounding.RoundMoney(
            baseFinancials.IndirectTotalPrimary + additionalIndirects.Sum(a => a.IndirectTotalPrimary));
        var totalContractFees = MoneyRounding.RoundMoney(
            baseFinancials.TotalFeesAndContributionsPrimary + additionalIndirects.Sum(a => a.TotalFeesAndContributionsPrimary));

        var propIndirects = certificate.ApplyProportionalIndirects && totalContractDirect > 0m && totalContractIndirects > 0m
            ? MoneyRounding.RoundMoney((totalContractIndirects * directCurrent) / totalContractDirect)
            : 0.0000m;

        var propFees = certificate.ApplyProportionalFees && totalContractDirect > 0m && totalContractFees > 0m
            ? MoneyRounding.RoundMoney((totalContractFees * directCurrent) / totalContractDirect)
            : 0.0000m;

        var subtotalBeforeAdjustment = MoneyRounding.RoundMoney(directCurrent + propIndirects + propFees);
        var grossCurrent = MoneyRounding.RoundMoney(subtotalBeforeAdjustment * certificate.IndexAdjustmentFactor);
        var indexAdjustmentAmount = MoneyRounding.RoundMoney(grossCurrent - subtotalBeforeAdjustment);

        var retentionAmount = MoneyRounding.RoundMoney(grossCurrent * (certificate.RetentionFundPercent / 100m));
        var advanceDeductionAmount = MoneyRounding.RoundMoney(grossCurrent * (certificate.AdvanceDeductionPercent / 100m));
        var netPayablePrimary = MoneyRounding.RoundMoney(grossCurrent - retentionAmount - advanceDeductionAmount);

        var netSecondaryAbs = MoneyRounding.RoundMoney(BudgetCalculationEngine.ConvertCurrency(
            Math.Abs(netPayablePrimary),
            certificate.BaseCurrencyCode,
            certificate.SecondaryCurrencyCode,
            certificate.BaseCurrencyCode,
            certificate.SecondaryCurrencyCode,
            certificate.AppliedExchangeRateValue));
        var netPayableSecondary = netPayablePrimary < 0m ? -netSecondaryAbs : netSecondaryAbs;

        var overallPrevPct = totalContractDirect > 0m
            ? MoneyRounding.Divide(previousAccumulatedAll * 100m, totalContractDirect, MoneyRounding.AmountDecimals)
            : 0.0000m;
        var overallCurrPct = totalContractDirect > 0m
            ? MoneyRounding.Divide(directCurrent * 100m, totalContractDirect, MoneyRounding.AmountDecimals)
            : 0.0000m;
        var overallAccPct = totalContractDirect > 0m
            ? MoneyRounding.Divide(directAccumulatedAll * 100m, totalContractDirect, MoneyRounding.AmountDecimals)
            : 0.0000m;

        certificate.ApplyCalculatedTotals(
            directCurrent,
            directAccumulatedAll,
            propIndirects,
            propFees,
            subtotalBeforeAdjustment,
            indexAdjustmentAmount,
            grossCurrent,
            retentionAmount,
            advanceDeductionAmount,
            netPayablePrimary,
            netPayableSecondary,
            overallPrevPct,
            overallCurrPct,
            overallAccPct);

        return builtLines;
    }

    public static string ComputeSnapshotSha256(WorkCertificate cert)
    {
        ArgumentNullException.ThrowIfNull(cert);

        var sb = new StringBuilder();
        sb.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"CERT|{cert.ProjectId}|{cert.BudgetVersionId}|{cert.CertificateNumber}|{cert.PeriodStart:yyyy-MM-dd}|{cert.PeriodEnd:yyyy-MM-dd}|{cert.IssueDate:yyyy-MM-dd}|FX:{cert.AppliedExchangeRateValue:F6}|IDX:{cert.IndexAdjustmentFactor:F6}|RET:{cert.RetentionFundPercent:F4}|ADV:{cert.AdvanceDeductionPercent:F4}|NET:{cert.NetPayablePrimary:F4}"));

        foreach (var line in cert.Lines.OrderBy(l => l.ItemCode, StringComparer.Ordinal))
        {
            sb.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"LINE|{line.ItemCode}|{line.ContractQuantity:F4}|{line.UnitPriceSnapshot:F4}|{line.PreviousCertifiedQuantity:F4}|{line.CurrentPeriodQuantity:F4}|{line.AccumulatedQuantity:F4}|{line.CurrentPeriodAmount:F4}"));
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(hash);
    }

    public static void EnsureVersionCertifiable(BudgetVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);

        if (version.Type != BudgetVersionType.Base)
        {
            throw new InvalidOperationException(
                "Los certificados de obra deben vincularse a una versión BASE aprobada (los adicionales aprobados se incorporan automáticamente).");
        }

        if (version.Status != BudgetVersionStatus.Issued && version.Status != BudgetVersionStatus.Frozen)
        {
            throw new InvalidOperationException(
                $"Solo se pueden emitir certificados sobre versiones en estado EMITIDO o CONGELADO (versión {version.VersionCode} está en estado {version.Status.ToString().ToUpperInvariant()}).");
        }
    }
}
