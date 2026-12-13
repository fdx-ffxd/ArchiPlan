using System.Reflection;
using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Entities;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class PlanningAndInvestmentCurveTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid ProjectId = Guid.NewGuid();

    private static BudgetVersion CreateVersionWithTwoChapters(
        out ProjectChapter ch1,
        out ProjectChapter ch2,
        out ProjectItem item1,
        out ProjectItem item2)
    {
        var now = DateTimeOffset.UtcNow;
        var version = BudgetVersion.Create(
            TenantId,
            ProjectId,
            1,
            BudgetVersionType.Base,
            null,
            "ARS",
            "USD",
            now,
            null,
            1000.000000m,
            new DateOnly(2026, 1, 1),
            "MEP",
            null);

        ch1 = ProjectChapter.Create(TenantId, version.Id, null, "R01", "Estructura", null, 1);
        var sub1 = ProjectSubChapter.Create(TenantId, ch1.Id, null, "R01", "R01.01", "Hormigón", null, 1);
        item1 = ProjectItem.Create(TenantId, sub1.Id, null, "R01.01", "R01.01.001", "Losa", "m2", 100m, "H30", 1);
        var res1 = ProjectItemResource.Create(
            TenantId, item1.Id, null, "MAT-0001", ResourceType.Material, "Hormigón", "m3", "ARS", 1_000m, 1m, 0m);
        AttachHierarchy(version, ch1, sub1, item1, [res1]);

        ch2 = ProjectChapter.Create(TenantId, version.Id, null, "R02", "Albañilería", null, 2);
        var sub2 = ProjectSubChapter.Create(TenantId, ch2.Id, null, "R02", "R02.01", "Mampostería", null, 1);
        item2 = ProjectItem.Create(TenantId, sub2.Id, null, "R02.01", "R02.01.001", "Muro", "m2", 50m, "Ladrillo", 1);
        var res2 = ProjectItemResource.Create(
            TenantId, item2.Id, null, "MAT-0002", ResourceType.Material, "Ladrillo", "u", "ARS", 1_000m, 1m, 0m);
        AttachHierarchy(version, ch2, sub2, item2, [res2]);

        return version;
    }

    private static void AttachHierarchy(
        BudgetVersion version,
        ProjectChapter chapter,
        ProjectSubChapter sub,
        ProjectItem item,
        IEnumerable<ProjectItemResource> resources)
    {
        var chaptersField = typeof(BudgetVersion).GetField("_chapters", BindingFlags.NonPublic | BindingFlags.Instance)!;
        ((List<ProjectChapter>)chaptersField.GetValue(version)!).Add(chapter);

        var subsField = typeof(ProjectChapter).GetField("_subChapters", BindingFlags.NonPublic | BindingFlags.Instance)!;
        ((List<ProjectSubChapter>)subsField.GetValue(chapter)!).Add(sub);

        var itemsField = typeof(ProjectSubChapter).GetField("_items", BindingFlags.NonPublic | BindingFlags.Instance)!;
        ((List<ProjectItem>)itemsField.GetValue(sub)!).Add(item);

        var resField = typeof(ProjectItem).GetField("_resources", BindingFlags.NonPublic | BindingFlags.Instance)!;
        ((List<ProjectItemResource>)resField.GetValue(item)!).AddRange(resources);
    }

    [Fact]
    public void CriticalPathScheduler_AllowsValidFinishToStartChain()
    {
        var calendar = new WorkCalendar(new DateOnly(2026, 1, 5), includeSaturdays: false);
        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        var id3 = Guid.NewGuid();
        var tasks = new List<CpmTaskInput>
        {
            new(id1, "T01", ScheduleTaskLevel.Item, null, 5, 5m, 0m, 1, 1, LaborTradeCatalog.DefaultCode, false, default, default),
            new(id2, "T02", ScheduleTaskLevel.Item, null, 10, 10m, 0m, 1, 1, LaborTradeCatalog.DefaultCode, false, default, default),
            new(id3, "T03", ScheduleTaskLevel.Item, null, 5, 5m, 0m, 1, 1, LaborTradeCatalog.DefaultCode, false, default, default)
        };
        var deps = new List<CpmDependencyInput>
        {
            new(id2, id1, ScheduleDependencyType.FS, 0),
            new(id3, id2, ScheduleDependencyType.FS, 0)
        };

        var result = CriticalPathScheduler.Calculate(tasks, deps, calendar);
        result.ProjectDurationWorkDays.Should().Be(20);
        result.CriticalPathTaskCodes.Should().Equal("T01", "T02", "T03");
    }

    [Fact]
    public void CriticalPathScheduler_RejectsTwoNodeCycle()
    {
        var calendar = new WorkCalendar(new DateOnly(2026, 1, 5), includeSaturdays: false);
        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        var tasks = new List<CpmTaskInput>
        {
            new(id1, "T01", ScheduleTaskLevel.Item, null, 5, 5m, 0m, 1, 1, LaborTradeCatalog.DefaultCode, false, default, default),
            new(id2, "T02", ScheduleTaskLevel.Item, null, 5, 5m, 0m, 1, 1, LaborTradeCatalog.DefaultCode, false, default, default)
        };
        var deps = new List<CpmDependencyInput>
        {
            new(id2, id1, ScheduleDependencyType.FS, 0),
            new(id1, id2, ScheduleDependencyType.FS, 0)
        };

        var act = () => CriticalPathScheduler.Calculate(tasks, deps, calendar);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Dependencia circular*T01 -> T02 -> T01*");
    }

    [Fact]
    public void CriticalPathScheduler_RejectsThreeNodeCycle()
    {
        var calendar = new WorkCalendar(new DateOnly(2026, 1, 5), includeSaturdays: false);
        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        var id3 = Guid.NewGuid();
        var tasks = new List<CpmTaskInput>
        {
            new(id1, "T01", ScheduleTaskLevel.Item, null, 5, 5m, 0m, 1, 1, LaborTradeCatalog.DefaultCode, false, default, default),
            new(id2, "T02", ScheduleTaskLevel.Item, null, 5, 5m, 0m, 1, 1, LaborTradeCatalog.DefaultCode, false, default, default),
            new(id3, "T03", ScheduleTaskLevel.Item, null, 5, 5m, 0m, 1, 1, LaborTradeCatalog.DefaultCode, false, default, default)
        };
        var deps = new List<CpmDependencyInput>
        {
            new(id2, id1, ScheduleDependencyType.FS, 0),
            new(id3, id2, ScheduleDependencyType.FS, 0),
            new(id1, id3, ScheduleDependencyType.FS, 0)
        };

        var act = () => CriticalPathScheduler.Calculate(tasks, deps, calendar);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Dependencia circular*T01 -> T02 -> T03 -> T01*");
    }

    [Fact]
    public void CriticalPathScheduler_RejectsMissingPredecessor()
    {
        var calendar = new WorkCalendar(new DateOnly(2026, 1, 5), includeSaturdays: false);
        var id1 = Guid.NewGuid();
        var tasks = new List<CpmTaskInput>
        {
            new(id1, "T01", ScheduleTaskLevel.Item, null, 5, 5m, 0m, 1, 1, LaborTradeCatalog.DefaultCode, false, default, default)
        };
        var deps = new List<CpmDependencyInput>
        {
            new(id1, Guid.NewGuid(), ScheduleDependencyType.FS, 0)
        };

        var act = () => CriticalPathScheduler.Calculate(tasks, deps, calendar);
        act.Should().Throw<ArgumentException>()
            .WithMessage("*no existe*");
    }

    [Fact]
    public void ProrateAmountAcrossMonths_PrimeDaysAcrossThreeMonths_ReconcilesExactPenny()
    {
        // Jan 20..31 (12 days) + Feb 1..28 (28 days) + Mar 1..7 (7 days) = 47 prime days
        var start = new DateOnly(2026, 1, 20);
        var end = new DateOnly(2026, 3, 7);
        var total = 100_000.00m;

        var segments = InvestmentCurveCalculator.ProrateAmountAcrossMonths(start, end, total);

        segments.Should().HaveCount(3);
        segments[0].PeriodCode.Should().Be("2026-01");
        segments[1].PeriodCode.Should().Be("2026-02");
        segments[2].PeriodCode.Should().Be("2026-03");

        segments[0].Amount.Should().Be(25_531.91m);
        segments[1].Amount.Should().Be(59_574.47m);
        segments[2].Amount.Should().Be(14_893.62m);

        var sum = segments.Sum(s => s.Amount);
        sum.Should().Be(100_000.00m);
    }

    [Fact]
    public void Calculate_ExactQuadratureAndIccAdjustmentAndCertifiedAndActualCurves()
    {
        var now = DateTimeOffset.UtcNow;
        var version = CreateVersionWithTwoChapters(out var ch1, out var ch2, out var item1, out _);
        version.Freeze("B".PadRight(64, 'B'), now);
        // BudgetDirectTotal = 100,000 (ch1) + 50,000 (ch2) = 150,000 ARS

        // Task 1: ch1 across Jan 15..Feb 13 (17 days Jan + 13 days Feb = 30 days)
        // Task 2: ch2 across Feb 14..Mar 15 (15 days Feb + 15 days Mar = 30 days)
        var t1 = ScheduleTask.Create(TenantId, ProjectId, version.Id, "T01", "Estructura",
            new DateOnly(2026, 1, 15), new DateOnly(2026, 2, 13), 0m, ch1.Id, null, null, 1, now, ScheduleTaskLevel.ChapterSummary);
        var t2 = ScheduleTask.Create(TenantId, ProjectId, version.Id, "T02", "Albañilería",
            new DateOnly(2026, 2, 14), new DateOnly(2026, 3, 15), 0m, ch2.Id, null, null, 2, now, ScheduleTaskLevel.ChapterSummary);

        // Issued certificate in Feb 2026 for 40 m2 of item1 (= 40,000 ARS)
        var cert = WorkCertificate.Create(
            TenantId, ProjectId, version.Id, 1,
            new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28), new DateOnly(2026, 3, 1),
            "ARS", "USD", 1000m, new DateOnly(2026, 2, 28), "MEP",
            null, null, null, 1.000000m, 0m, 0m, false, false, null, now);
        WorkCertificateCalculator.CalculateAndApply(cert, version, [], [], [new(item1.Id, 40m)]);
        cert.Issue(WorkCertificateCalculator.ComputeSnapshotSha256(cert), now);

        // Actual paid expense in Jan 2026: 30,000 ARS; and in Feb 2026: 25 USD @ 1,000 = 25,000 ARS
        var expJan = ActualExecutionExpense.Create(
            TenantId, ProjectId, version.Id, item1.Id, null,
            new DateOnly(2026, 1, 25), null, null, "FC-001", 30m, 30_000m, "ARS", 1_000m,
            ExecutionExpenseCategory.Material, null, now);
        var expFeb = ActualExecutionExpense.Create(
            TenantId, ProjectId, version.Id, item1.Id, null,
            new DateOnly(2026, 2, 20), null, null, "FC-002", 25m, 25m, "USD", 1_000m,
            ExecutionExpenseCategory.Material, null, now);

        // ICC series: 2026-01 = 100, 2026-02 = 110 (+10%), 2026-03 = 125 (+25%)
        var idx1 = PriceIndexRecord.Create(null, PriceIndexType.ICC, 2026, 1, 100m, 0m, "CAC", now);
        var idx2 = PriceIndexRecord.Create(null, PriceIndexType.ICC, 2026, 2, 110m, 10m, "CAC", now);
        var idx3 = PriceIndexRecord.Create(null, PriceIndexType.ICC, 2026, 3, 125m, 13.6364m, "CAC", now);

        var curve = InvestmentCurveCalculator.Calculate(
            version,
            [t1, t2],
            [cert],
            [expJan, expFeb],
            [idx1, idx2, idx3],
            currencyMode: "BASE",
            indexType: "ICC",
            basePeriodCode: "2026-01");

        curve.BudgetDirectTotal.Should().Be(150_000.0000m);
        curve.ScheduledPlannedTotal.Should().Be(150_000.0000m);
        curve.UnscheduledBudgetAmount.Should().Be(0.0000m);
        curve.Points.Should().HaveCount(3);

        // Exact quadrature: SUM(PlannedMonthly) == BudgetDirectTotal
        curve.Points.Sum(p => p.PlannedMonthly).Should().Be(150_000.0000m);
        curve.Points[^1].PlannedCumulative.Should().Be(150_000.0000m);

        // Jan 15..30 (Mon-Fri) = 12 workdays; Feb 2..13 (Mon-Fri) = 10 workdays -> total 22 workdays
        // Jan: 100,000 * 12/22 = 54,545.45; factor 1.000000 -> adjusted = 54,545.45
        var jan = curve.Points[0];
        jan.PeriodCode.Should().Be("2026-01");
        jan.IndexFactorApplied.Should().Be(1.000000m);
        jan.PlannedMonthly.Should().Be(54_545.45m);
        jan.PlannedAdjustedMonthly.Should().Be(54_545.45m);
        jan.CertifiedMonthly.Should().Be(0.00m);
        jan.ActualPaidMonthly.Should().Be(30_000.00m);

        // Feb: ch1 residual (45,454.55) + ch2 (Feb 16..27 = 10 workdays, Mar 2..13 = 10 workdays -> 25,000) = 70,454.55; factor 1.10
        var feb = curve.Points[1];
        feb.PeriodCode.Should().Be("2026-02");
        feb.IndexFactorApplied.Should().Be(1.100000m);
        feb.PlannedMonthly.Should().Be(70_454.55m);
        feb.PlannedAdjustedMonthly.Should().Be(77_500.01m);
        feb.CertifiedMonthly.Should().Be(40_000.00m);
        feb.ActualPaidMonthly.Should().Be(25_000.00m);
        feb.ActualPaidCumulative.Should().Be(55_000.00m);
        feb.CertifiedVsPlannedVariance.Should().Be(40_000.00m - 125_000.00m);
        feb.ActualVsPlannedVariance.Should().Be(55_000.00m - 125_000.00m);

        // Mar: ch2 residual (25,000); factor 1.25 -> adjusted = 31,250
        var mar = curve.Points[2];
        mar.PeriodCode.Should().Be("2026-03");
        mar.IndexFactorApplied.Should().Be(1.250000m);
        mar.PlannedMonthly.Should().Be(25_000.00m);
        mar.PlannedAdjustedMonthly.Should().Be(31_250.00m);
        curve.PlannedAdjustedTotal.Should().Be(54_545.45m + 77_500.01m + 31_250.00m);
        curve.CertifiedTotal.Should().Be(40_000.0000m);
        curve.ActualPaidTotal.Should().Be(55_000.0000m);
    }

    [Fact]
    public void ProrateAmountAcrossMonths_ByWorkingDays_RespectsSaturdaysAndHolidaysWithExactQuadrature()
    {
        // Jan 26..Feb 6, 2026:
        // Mon-Fri without holidays: Jan 26..30 (5 workdays) + Feb 2..6 (5 workdays) = 10 workdays -> 50% / 50%
        var monFriCal = new WorkCalendar(new DateOnly(2026, 1, 26), includeSaturdays: false);
        var monFri = InvestmentCurveCalculator.ProrateAmountAcrossMonths(
            new DateOnly(2026, 1, 26), new DateOnly(2026, 2, 6), 100_000m, monFriCal);
        monFri.Should().HaveCount(2);
        monFri[0].Amount.Should().Be(50_000.0000m);
        monFri[1].Amount.Should().Be(50_000.0000m);

        // With holiday on Jan 28: Jan has 4 workdays, Feb has 5 workdays -> 4/9 vs 5/9
        var holidayCal = new WorkCalendar(
            new DateOnly(2026, 1, 26), includeSaturdays: false, [new DateOnly(2026, 1, 28)]);
        var withHoliday = InvestmentCurveCalculator.ProrateAmountAcrossMonths(
            new DateOnly(2026, 1, 26), new DateOnly(2026, 2, 6), 100_000m, holidayCal);
        withHoliday[0].Amount.Should().Be(44_444.44m);
        withHoliday[1].Amount.Should().Be(55_555.56m);
        withHoliday.Sum(x => x.Amount).Should().Be(100_000.00m);

        // With IncludeSaturdays = true (Jan 31 is Saturday): Jan has 6 workdays, Feb has 5 workdays -> 6/11 vs 5/11
        var satCal = new WorkCalendar(new DateOnly(2026, 1, 26), includeSaturdays: true);
        var withSat = InvestmentCurveCalculator.ProrateAmountAcrossMonths(
            new DateOnly(2026, 1, 26), new DateOnly(2026, 2, 6), 100_000m, satCal);
        withSat[0].Amount.Should().Be(54_545.45m);
        withSat[1].Amount.Should().Be(45_454.55m);
        withSat.Sum(x => x.Amount).Should().Be(100_000.00m);
    }
}
