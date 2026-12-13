using System.Globalization;
using ArchBudget.Domain.Common;
using ArchBudget.Domain.Entities;

namespace ArchBudget.Domain.Calculators;

public sealed record InvestmentCurveMonthPoint(
    string PeriodCode,
    int Year,
    int Month,
    decimal IndexFactorApplied,
    decimal PlannedMonthly,
    decimal PlannedCumulative,
    decimal PlannedAdjustedMonthly,
    decimal PlannedAdjustedCumulative,
    decimal CertifiedMonthly,
    decimal CertifiedCumulative,
    decimal ActualPaidMonthly,
    decimal ActualPaidCumulative,
    decimal CertifiedVsPlannedVariance,
    decimal ActualVsPlannedVariance,
    decimal ActualVsCertifiedVariance);

public sealed record InvestmentCurveResult(
    Guid ProjectId,
    Guid BudgetVersionId,
    string VersionCode,
    string CurrencyMode,
    string CurrencyCode,
    string IndexType,
    string? BaseIndexPeriodCode,
    decimal AppliedExchangeRateValue,
    DateOnly AppliedExchangeRateDate,
    decimal BudgetDirectTotal,
    decimal ScheduledPlannedTotal,
    decimal UnscheduledBudgetAmount,
    decimal PlannedAdjustedTotal,
    decimal CertifiedTotal,
    decimal ActualPaidTotal,
    IReadOnlyList<InvestmentCurveMonthPoint> Points);

public static class InvestmentCurveCalculator
{
    public static IReadOnlyList<(int Year, int Month, int ActiveDays)> SplitTaskDaysByMonth(
        DateOnly startDate,
        DateOnly endDate)
    {
        if (endDate < startDate)
        {
            throw new ArgumentException("La fecha de fin no puede ser anterior a la fecha de inicio.");
        }

        var segments = new List<(int Year, int Month, int ActiveDays)>();
        var cursor = startDate;

        while (cursor <= endDate)
        {
            var daysInMonth = DateTime.DaysInMonth(cursor.Year, cursor.Month);
            var monthEnd = new DateOnly(cursor.Year, cursor.Month, daysInMonth);
            var segmentEnd = monthEnd < endDate ? monthEnd : endDate;
            var activeDays = (segmentEnd.DayNumber - cursor.DayNumber) + 1;

            segments.Add((cursor.Year, cursor.Month, activeDays));
            cursor = segmentEnd.AddDays(1);
        }

        return segments;
    }

    public static IReadOnlyList<(int Year, int Month, int ActiveWorkDays)> SplitTaskWorkDaysByMonth(
        DateOnly startDate,
        DateOnly endDate,
        WorkCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        if (endDate < startDate)
        {
            throw new ArgumentException("La fecha de fin no puede ser anterior a la fecha de inicio.");
        }

        var segments = new List<(int Year, int Month, int ActiveWorkDays)>();
        var cursor = startDate;

        while (cursor <= endDate)
        {
            var daysInMonth = DateTime.DaysInMonth(cursor.Year, cursor.Month);
            var monthEnd = new DateOnly(cursor.Year, cursor.Month, daysInMonth);
            var segmentEnd = monthEnd < endDate ? monthEnd : endDate;

            var activeWorkDays = 0;
            for (var d = cursor; d <= segmentEnd; d = d.AddDays(1))
            {
                if (calendar.IsWorkDay(d))
                {
                    activeWorkDays++;
                }
            }

            if (activeWorkDays > 0)
            {
                segments.Add((cursor.Year, cursor.Month, activeWorkDays));
            }

            cursor = segmentEnd.AddDays(1);
        }

        return segments;
    }

    public static IReadOnlyList<(string PeriodCode, decimal Amount)> ProrateAmountAcrossMonths(
        DateOnly startDate,
        DateOnly endDate,
        decimal totalAmount,
        WorkCalendar? calendar = null)
    {
        var segments = calendar is not null
            ? SplitTaskWorkDaysByMonth(startDate, endDate, calendar)
            : SplitTaskDaysByMonth(startDate, endDate);

        if (segments.Count == 0)
        {
            // Fallback when a manual range contains zero working days (e.g. single Sunday milestone)
            segments = SplitTaskDaysByMonth(startDate, endDate);
        }

        var totalDays = segments.Sum(s => s.Item3);
        var roundedTotal = MoneyRounding.RoundMoney(totalAmount);

        var result = new List<(string PeriodCode, decimal Amount)>(segments.Count);
        var allocated = 0.0000m;

        for (var i = 0; i < segments.Count; i++)
        {
            var seg = segments[i];
            var periodCode = FormatPeriod(seg.Item1, seg.Item2);
            decimal amount;

            if (i == segments.Count - 1)
            {
                // Exact residual reconciliation in the last active month so SUM == roundedTotal to 0.0000
                amount = MoneyRounding.RoundMoney(roundedTotal - allocated);
            }
            else
            {
                amount = MoneyRounding.RoundMoney((roundedTotal * seg.Item3) / totalDays);
                allocated = MoneyRounding.RoundMoney(allocated + amount);
            }

            result.Add((periodCode, amount));
        }

        return result;
    }

    public static InvestmentCurveResult Calculate(
        BudgetVersion version,
        IReadOnlyList<ScheduleTask> tasks,
        IReadOnlyList<WorkCertificate> issuedCertificates,
        IReadOnlyList<ActualExecutionExpense> actualExpenses,
        IReadOnlyList<PriceIndexRecord> priceIndices,
        string currencyMode = "BASE",
        string indexType = "NONE",
        string? basePeriodCode = null,
        IReadOnlyList<ProjectWorkHoliday>? holidays = null)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(tasks);
        ArgumentNullException.ThrowIfNull(issuedCertificates);
        ArgumentNullException.ThrowIfNull(actualExpenses);
        ArgumentNullException.ThrowIfNull(priceIndices);

        var normalizedCurrencyMode = NormalizeCurrencyMode(currencyMode);
        var normalizedIndexType = NormalizeIndexType(indexType);
        var useSecondary = string.Equals(normalizedCurrencyMode, "SECONDARY", StringComparison.Ordinal);

        var tree = BudgetCalculationEngine.Calculate(version);
        var currencyCode = useSecondary ? tree.SecondaryCurrencyCode : tree.BaseCurrencyCode;
        var budgetTotal = useSecondary ? tree.TotalSecondaryCurrency : tree.TotalPrimaryCurrency;

        var chapterAmounts = tree.Chapters.ToDictionary(
            c => c.ChapterId,
            c => useSecondary ? c.ChapterDirectTotalSecondary : c.ChapterDirectTotal);
        var subChapterAmounts = tree.Chapters
            .SelectMany(c => c.SubChapters)
            .ToDictionary(
                s => s.SubChapterId,
                s => useSecondary ? s.SubChapterDirectTotalSecondary : s.SubChapterDirectTotal);
        var itemAmounts = tree.Chapters
            .SelectMany(c => c.SubChapters)
            .SelectMany(s => s.Items)
            .ToDictionary(
                i => i.ItemId,
                i => useSecondary ? i.ItemDirectTotalSecondary : i.ItemDirectTotal);

        var plannedByMonth = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var scheduledTotal = 0.0000m;

        // Avoid duplicating CHAPTER_SUMMARY tasks that already own child ITEM tasks
        var summaryParentIds = tasks
            .Where(t => t.ParentSummaryTaskId.HasValue)
            .Select(t => t.ParentSummaryTaskId!.Value)
            .ToHashSet();

        WorkCalendar? workCalendar = null;
        if (tasks.Count > 0)
        {
            var calStart = version.ProjectStartDate ?? tasks.Min(t => t.StartDate);
            workCalendar = new WorkCalendar(
                calStart,
                version.IncludeSaturdays,
                holidays?.Select(h => h.HolidayDate));
        }

        foreach (var task in tasks)
        {
            if (summaryParentIds.Contains(task.Id))
            {
                continue;
            }

            var taskAmount = ResolveTaskAmount(task, chapterAmounts, subChapterAmounts, itemAmounts);
            scheduledTotal = MoneyRounding.RoundMoney(scheduledTotal + taskAmount);

            var prorated = ProrateAmountAcrossMonths(task.StartDate, task.EndDate, taskAmount, workCalendar);
            foreach (var (periodCode, amount) in prorated)
            {
                plannedByMonth[periodCode] = MoneyRounding.RoundMoney(
                    plannedByMonth.GetValueOrDefault(periodCode, 0m) + amount);
            }
        }

        // Certified monthly from Issued certificates (DirectCurrentPeriodAmount, converted if SECONDARY)
        var certifiedByMonth = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var cert in issuedCertificates.Where(c => c.Status == WorkCertificateStatus.Issued))
        {
            var periodCode = FormatPeriod(cert.PeriodEnd.Year, cert.PeriodEnd.Month);
            var certAmount = useSecondary
                ? BudgetCalculationEngine.ConvertCurrency(
                    cert.DirectCurrentPeriodAmount,
                    cert.BaseCurrencyCode,
                    cert.SecondaryCurrencyCode,
                    cert.BaseCurrencyCode,
                    cert.SecondaryCurrencyCode,
                    cert.AppliedExchangeRateValue)
                : cert.DirectCurrentPeriodAmount;

            certifiedByMonth[periodCode] = MoneyRounding.RoundMoney(
                certifiedByMonth.GetValueOrDefault(periodCode, 0m) + certAmount);
        }

        // Actual paid monthly from ActualExecutionExpense (homogenized using each payment's dated FX rate)
        var actualByMonth = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var exp in actualExpenses)
        {
            var periodCode = FormatPeriod(exp.PaymentDate.Year, exp.PaymentDate.Month);
            var paid = BudgetCalculationEngine.ConvertCurrency(
                exp.PaidAmount,
                exp.CurrencyCode,
                currencyCode,
                tree.BaseCurrencyCode,
                tree.SecondaryCurrencyCode,
                exp.AppliedExchangeRate);

            actualByMonth[periodCode] = MoneyRounding.RoundMoney(
                actualByMonth.GetValueOrDefault(periodCode, 0m) + paid);
        }

        var allMonths = BuildContiguousMonthAxis(plannedByMonth.Keys, certifiedByMonth.Keys, actualByMonth.Keys);

        // Prepare IPC/ICC series lookup
        var (resolvedBasePeriodCode, baseIndexValue, indexByMonth, orderedIndexSeries) = ResolveIndexSeries(
            normalizedIndexType,
            basePeriodCode,
            allMonths,
            priceIndices);

        var points = new List<InvestmentCurveMonthPoint>(allMonths.Count);
        var plannedCum = 0.0000m;
        var adjustedCum = 0.0000m;
        var certifiedCum = 0.0000m;
        var actualCum = 0.0000m;

        foreach (var (year, month, periodCode) in allMonths)
        {
            var planned = plannedByMonth.GetValueOrDefault(periodCode, 0.0000m);
            var certified = certifiedByMonth.GetValueOrDefault(periodCode, 0.0000m);
            var actual = actualByMonth.GetValueOrDefault(periodCode, 0.0000m);

            var factor = ResolveMonthFactor(
                normalizedIndexType,
                periodCode,
                baseIndexValue,
                indexByMonth,
                orderedIndexSeries);

            var adjusted = MoneyRounding.RoundMoney(planned * factor);

            plannedCum = MoneyRounding.RoundMoney(plannedCum + planned);
            adjustedCum = MoneyRounding.RoundMoney(adjustedCum + adjusted);
            certifiedCum = MoneyRounding.RoundMoney(certifiedCum + certified);
            actualCum = MoneyRounding.RoundMoney(actualCum + actual);

            var certVsPlanned = MoneyRounding.RoundMoney(certifiedCum - plannedCum);
            var actualVsPlanned = MoneyRounding.RoundMoney(actualCum - plannedCum);
            var actualVsCert = MoneyRounding.RoundMoney(actualCum - certifiedCum);

            points.Add(new InvestmentCurveMonthPoint(
                periodCode,
                year,
                month,
                factor,
                planned,
                plannedCum,
                adjusted,
                adjustedCum,
                certified,
                certifiedCum,
                actual,
                actualCum,
                certVsPlanned,
                actualVsPlanned,
                actualVsCert));
        }

        return new InvestmentCurveResult(
            tree.ProjectId,
            tree.BudgetVersionId,
            tree.VersionCode,
            normalizedCurrencyMode,
            currencyCode,
            normalizedIndexType,
            resolvedBasePeriodCode,
            tree.AppliedExchangeRateValue,
            tree.AppliedExchangeRateDate,
            budgetTotal,
            scheduledTotal,
            MoneyRounding.RoundMoney(budgetTotal - scheduledTotal),
            adjustedCum,
            certifiedCum,
            actualCum,
            points);
    }

    public static string FormatPeriod(int year, int month) =>
        string.Create(CultureInfo.InvariantCulture, $"{year:D4}-{month:D2}");

    private static decimal ResolveTaskAmount(
        ScheduleTask task,
        Dictionary<Guid, decimal> chapterAmounts,
        Dictionary<Guid, decimal> subChapterAmounts,
        Dictionary<Guid, decimal> itemAmounts)
    {
        if (task.ProjectItemId.HasValue && itemAmounts.TryGetValue(task.ProjectItemId.Value, out var itemVal))
        {
            return itemVal;
        }

        if (task.ProjectSubChapterId.HasValue && subChapterAmounts.TryGetValue(task.ProjectSubChapterId.Value, out var subVal))
        {
            return subVal;
        }

        if (task.ProjectChapterId.HasValue && chapterAmounts.TryGetValue(task.ProjectChapterId.Value, out var chVal))
        {
            return chVal;
        }

        return 0.0000m;
    }

    private static List<(int Year, int Month, string PeriodCode)> BuildContiguousMonthAxis(
        IEnumerable<string> plannedMonths,
        IEnumerable<string> certifiedMonths,
        IEnumerable<string> actualMonths)
    {
        var all = plannedMonths
            .Concat(certifiedMonths)
            .Concat(actualMonths)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        if (all.Count == 0)
        {
            return [];
        }

        var (startYear, startMonth) = ParsePeriod(all[0]);
        var (endYear, endMonth) = ParsePeriod(all[^1]);

        var axis = new List<(int Year, int Month, string PeriodCode)>();
        var y = startYear;
        var m = startMonth;

        while (y < endYear || (y == endYear && m <= endMonth))
        {
            axis.Add((y, m, FormatPeriod(y, m)));
            m++;
            if (m > 12)
            {
                m = 1;
                y++;
            }
        }

        return axis;
    }

    private static (int Year, int Month) ParsePeriod(string periodCode)
    {
        var parts = periodCode.Split('-');
        return (
            int.Parse(parts[0], CultureInfo.InvariantCulture),
            int.Parse(parts[1], CultureInfo.InvariantCulture));
    }

    private static (
        string? ResolvedBasePeriod,
        decimal? BaseIndexValue,
        Dictionary<string, decimal> IndexByMonth,
        List<(string PeriodCode, decimal Value)> OrderedSeries) ResolveIndexSeries(
        string normalizedIndexType,
        string? requestedBasePeriod,
        List<(int Year, int Month, string PeriodCode)> axis,
        IReadOnlyList<PriceIndexRecord> allIndices)
    {
        if (string.Equals(normalizedIndexType, "NONE", StringComparison.Ordinal))
        {
            return (null, null, [], []);
        }

        var targetEnum = PriceIndexRecord.ParseIndexType(normalizedIndexType);
        var byPeriod = new Dictionary<string, decimal>(StringComparer.Ordinal);

        foreach (var group in allIndices
            .Where(i => i.IndexType == targetEnum)
            .GroupBy(i => i.PeriodCode, StringComparer.Ordinal))
        {
            // Prefer tenant record over global if both exist for the same period
            var chosen = group.OrderByDescending(i => i.TenantId.HasValue).First();
            byPeriod[group.Key] = chosen.IndexValue;
        }

        var ordered = byPeriod
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .Select(kvp => (kvp.Key, kvp.Value))
            .ToList();

        if (ordered.Count == 0)
        {
            return (requestedBasePeriod, null, byPeriod, ordered);
        }

        string resolvedBase;
        decimal baseValue;

        if (!string.IsNullOrWhiteSpace(requestedBasePeriod) && byPeriod.TryGetValue(requestedBasePeriod.Trim(), out var exactBase))
        {
            resolvedBase = requestedBasePeriod.Trim();
            baseValue = exactBase;
        }
        else if (axis.Count > 0 && byPeriod.TryGetValue(axis[0].PeriodCode, out var firstAxisVal))
        {
            resolvedBase = axis[0].PeriodCode;
            baseValue = firstAxisVal;
        }
        else
        {
            resolvedBase = ordered[0].Key;
            baseValue = ordered[0].Value;
        }

        return (resolvedBase, baseValue, byPeriod, ordered);
    }

    private static decimal ResolveMonthFactor(
        string normalizedIndexType,
        string periodCode,
        decimal? baseIndexValue,
        Dictionary<string, decimal> indexByMonth,
        List<(string PeriodCode, decimal Value)> orderedSeries)
    {
        if (string.Equals(normalizedIndexType, "NONE", StringComparison.Ordinal)
            || !baseIndexValue.HasValue
            || orderedSeries.Count == 0)
        {
            return 1.000000m;
        }

        if (indexByMonth.TryGetValue(periodCode, out var exactVal))
        {
            return IndexationCalculator.CalculateFactor(baseIndexValue.Value, exactVal);
        }

        // Carry forward the latest index period <= periodCode, or earliest available if before series start
        var prior = orderedSeries.LastOrDefault(x => string.Compare(x.PeriodCode, periodCode, StringComparison.Ordinal) <= 0);
        var chosenVal = prior != default ? prior.Value : orderedSeries[0].Value;

        return IndexationCalculator.CalculateFactor(baseIndexValue.Value, chosenVal);
    }

    private static string NormalizeCurrencyMode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "BASE";
        }

        return raw.Trim().ToUpperInvariant() switch
        {
            "BASE" or "LOCAL" or "PRIMARY" => "BASE",
            "SECONDARY" or "FOREIGN" => "SECONDARY",
            _ => throw new ArgumentException($"Moneda de curva no válida: '{raw}'. Use BASE o SECONDARY.", nameof(raw))
        };
    }

    private static string NormalizeIndexType(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "NONE";
        }

        return raw.Trim().ToUpperInvariant() switch
        {
            "NONE" => "NONE",
            "IPC" => "IPC",
            "ICC" => "ICC",
            _ => throw new ArgumentException($"Índice de ajuste no válido: '{raw}'. Use NONE, IPC o ICC.", nameof(raw))
        };
    }
}
