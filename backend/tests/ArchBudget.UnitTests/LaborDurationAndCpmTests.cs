using ArchBudget.Domain.Calculators;
using ArchBudget.Domain.Entities;
using FluentAssertions;
using Xunit;

namespace ArchBudget.UnitTests;

public sealed class LaborDurationAndCpmTests
{
    [Fact]
    public void LaborDurationCalculator_BalancedCrew_ComputesExactDurationAndBilledHours()
    {
        var result = LaborDurationCalculator.Calculate(new LaborDurationInput(
            Quantity: 48m,
            OfficialHoursPerUnit: 0.500000m,
            HelperHoursPerUnit: 0.500000m,
            LaborConditioningFactor: 1.000000m,
            AssignedOfficials: 1,
            AssignedHelpers: 1,
            WorkdayHours: 8.0000m,
            DefaultOfficials: 1,
            DefaultHelpers: 1,
            RecommendedMaxCrews: 2));

        result.EffectiveOfficialHoursPerUnit.Should().Be(0.500000m);
        result.EffectiveHelperHoursPerUnit.Should().Be(0.500000m);
        result.OfficialDurationDays.Should().Be(3.000000m);
        result.HelperDurationDays.Should().Be(3.000000m);
        result.RawDurationDays.Should().Be(3.000000m);
        result.ScheduledDurationDays.Should().Be(3);
        result.RoundingRemainderDays.Should().Be(0.000000m);
        result.IsOverSaturated.Should().BeFalse();
        result.IsCrewImbalanced.Should().BeFalse();
        result.EffectiveBilledOfficialHoursPerUnit.Should().Be(0.500000m);
        result.EffectiveBilledHelperHoursPerUnit.Should().Be(0.500000m);
    }

    [Fact]
    public void LaborDurationCalculator_ImbalancedCrew_OneOfficialThreeHelpers_FlagsBottleneckAndBillsIdleHelpers()
    {
        // Option A — Real Crew Bottleneck: 1 Official takes 3 days, 3 Helpers finish their work in 1 day,
        // so task duration stays 3 days and all 3 Helpers are billed for 3 days (idle ratio = 2/3 = 66.67% > 35%).
        var result = LaborDurationCalculator.Calculate(new LaborDurationInput(
            Quantity: 48m,
            OfficialHoursPerUnit: 0.500000m,
            HelperHoursPerUnit: 0.500000m,
            LaborConditioningFactor: 1.000000m,
            AssignedOfficials: 1,
            AssignedHelpers: 3,
            WorkdayHours: 8.0000m,
            DefaultOfficials: 1,
            DefaultHelpers: 1,
            RecommendedMaxCrews: 2));

        result.OfficialDurationDays.Should().Be(3.000000m);
        result.HelperDurationDays.Should().Be(1.000000m);
        result.RawDurationDays.Should().Be(3.000000m);
        result.ScheduledDurationDays.Should().Be(3);
        result.RoundingRemainderDays.Should().Be(0.000000m);
        result.IsCrewImbalanced.Should().BeTrue();
        result.ImbalanceIdleRatio.Should().Be(0.666667m);
        result.IsOverSaturated.Should().BeTrue();
        result.EffectiveBilledOfficialHoursPerUnit.Should().Be(0.500000m);
        result.EffectiveBilledHelperHoursPerUnit.Should().Be(1.500000m);
    }

    [Fact]
    public void LaborDurationCalculator_CeilingRounding_NeverAllowsHalfDaysAndComputesExactRemainder()
    {
        // 20 m2 * 1.0 hs/m2 / (1 Of * 8h) = 2.5 days -> Ceiling = 3 days, remainder = 0.500000 days
        // Billed hours/unit = (3 * 1 * 8) / 20 = 1.200000 hs/m2
        var result = LaborDurationCalculator.Calculate(new LaborDurationInput(
            Quantity: 20m,
            OfficialHoursPerUnit: 1.000000m,
            HelperHoursPerUnit: 1.000000m,
            LaborConditioningFactor: 1.000000m,
            AssignedOfficials: 1,
            AssignedHelpers: 1,
            WorkdayHours: 8.0000m,
            DefaultOfficials: 1,
            DefaultHelpers: 1,
            RecommendedMaxCrews: 2));

        result.RawDurationDays.Should().Be(2.500000m);
        result.ScheduledDurationDays.Should().Be(3);
        result.RoundingRemainderDays.Should().Be(0.500000m);
        result.EffectiveBilledOfficialHoursPerUnit.Should().Be(1.200000m);
        result.EffectiveBilledHelperHoursPerUnit.Should().Be(1.200000m);
    }

    [Fact]
    public void LaborDurationCalculator_ZeroQuantity_ProducesZeroDurationWithoutDivisionByZero()
    {
        var result = LaborDurationCalculator.Calculate(new LaborDurationInput(
            Quantity: 0m,
            OfficialHoursPerUnit: 1.250000m,
            HelperHoursPerUnit: 0.750000m,
            LaborConditioningFactor: 1.200000m,
            AssignedOfficials: 1,
            AssignedHelpers: 1,
            WorkdayHours: 8.0000m,
            DefaultOfficials: 1,
            DefaultHelpers: 1,
            RecommendedMaxCrews: 2));

        result.RawDurationDays.Should().Be(0.000000m);
        result.ScheduledDurationDays.Should().Be(0);
        result.RoundingRemainderDays.Should().Be(0.000000m);
        result.EffectiveBilledOfficialHoursPerUnit.Should().Be(1.500000m);
        result.EffectiveBilledHelperHoursPerUnit.Should().Be(0.900000m);
    }

    [Fact]
    public void LaborDurationCalculator_MissingRequiredOfficialOrHelper_ThrowsDeterministicValidationError()
    {
        var missingOfficial = () => LaborDurationCalculator.Calculate(new LaborDurationInput(
            10m, 0.8m, 0.4m, 1.0m, 0, 1, 8m, 1, 1, 2));
        missingOfficial.Should().Throw<ArgumentException>()
            .WithMessage("*al menos 1 Oficial*");

        var missingHelper = () => LaborDurationCalculator.Calculate(new LaborDurationInput(
            10m, 0.8m, 0.4m, 1.0m, 1, 0, 8m, 1, 1, 2));
        missingHelper.Should().Throw<ArgumentException>()
            .WithMessage("*al menos 1 Ayudante*");
    }

    [Fact]
    public void WorkCalendar_ProjectsDatesCorrectlyForMonFriVsMonSatAndHolidays()
    {
        // 2026-06-01 is Monday
        var monday = new DateOnly(2026, 6, 1);

        // Mon-Fri: 6 working days -> Mon 1, Tue 2, Wed 3, Thu 4, Fri 5, Mon 8
        var monFri = new WorkCalendar(monday, includeSaturdays: false);
        var (mfStart, mfEnd) = monFri.GetTaskCalendarDates(0, 6);
        mfStart.Should().Be(new DateOnly(2026, 6, 1));
        mfEnd.Should().Be(new DateOnly(2026, 6, 8));

        // Mon-Sat: 6 working days -> Mon 1..Sat 6
        var monSat = new WorkCalendar(monday, includeSaturdays: true);
        var (msStart, msEnd) = monSat.GetTaskCalendarDates(0, 6);
        msStart.Should().Be(new DateOnly(2026, 6, 1));
        msEnd.Should().Be(new DateOnly(2026, 6, 6));

        // Mon-Fri + Holiday on Wed 2026-06-03: 6 working days -> ends Tue 2026-06-09
        var withHoliday = new WorkCalendar(monday, includeSaturdays: false, [new DateOnly(2026, 6, 3)]);
        var (hStart, hEnd) = withHoliday.GetTaskCalendarDates(0, 6);
        hStart.Should().Be(new DateOnly(2026, 6, 1));
        hEnd.Should().Be(new DateOnly(2026, 6, 9));
        withHoliday.IsWorkDay(new DateOnly(2026, 6, 3)).Should().BeFalse();
    }

    [Fact]
    public void CriticalPathScheduler_ComputesMultiPredecessorFsSsFfWithCuringLagFloatsAndSummaryRollup()
    {
        var calendar = new WorkCalendar(new DateOnly(2026, 6, 1), includeSaturdays: false);

        var summaryId = Guid.NewGuid();
        var t1Id = Guid.NewGuid();
        var t2Id = Guid.NewGuid();
        var t3Id = Guid.NewGuid();
        var t4Id = Guid.NewGuid();

        var tasks = new List<CpmTaskInput>
        {
            new(summaryId, "R01", ScheduleTaskLevel.ChapterSummary, null, 0, 0m, 0m, 0, 0, LaborTradeCatalog.DefaultCode, false, default, default),
            new(t1Id, "T01", ScheduleTaskLevel.Item, summaryId, 4, 3.600000m, 0.400000m, 2, 2, "HORMIGON_ARMADO", false, default, default),
            new(t2Id, "T02", ScheduleTaskLevel.Item, summaryId, 3, 2.500000m, 0.500000m, 1, 1, "ALBANILERIA", false, default, default),
            new(t3Id, "T03", ScheduleTaskLevel.Item, null, 3, 3.000000m, 0.000000m, 1, 1, "ELECTRICIDAD", false, default, default),
            new(t4Id, "T04", ScheduleTaskLevel.Item, null, 2, 2.000000m, 0.000000m, 1, 1, "PINTURA", false, default, default)
        };

        var deps = new List<CpmDependencyInput>
        {
            // T02 starts after T01 finishes + 7 workdays curing lag (ES = 4 + 7 = 11, EF = 14)
            new(t2Id, t1Id, ScheduleDependencyType.FS, 7),
            // T03 starts 1 workday after T01 starts (SS + 1 -> ES = 1, EF = 4)
            new(t3Id, t1Id, ScheduleDependencyType.SS, 1),
            // T04 depends on T02 (FS -> ES = 14, EF = 16) AND T03 (FF -> EF >= EF(T03) = 4)
            new(t4Id, t2Id, ScheduleDependencyType.FS, 0),
            new(t4Id, t3Id, ScheduleDependencyType.FF, 0)
        };

        var result = CriticalPathScheduler.Calculate(tasks, deps, calendar);

        result.ProjectDurationWorkDays.Should().Be(16);
        result.CriticalPathTaskCodes.Should().Equal("T01", "T02", "T04");
        result.TotalRoundingRemainderDays.Should().Be(0.900000m);

        var r1 = result.TasksById[t1Id];
        r1.EarlyStartWorkDay.Should().Be(0);
        r1.EarlyFinishWorkDay.Should().Be(4);
        r1.TotalFloatDays.Should().Be(0);
        r1.IsCritical.Should().BeTrue();

        var r2 = result.TasksById[t2Id];
        r2.EarlyStartWorkDay.Should().Be(11);
        r2.EarlyFinishWorkDay.Should().Be(14);
        r2.TotalFloatDays.Should().Be(0);
        r2.IsCritical.Should().BeTrue();

        var r3 = result.TasksById[t3Id];
        r3.EarlyStartWorkDay.Should().Be(1);
        r3.EarlyFinishWorkDay.Should().Be(4);
        r3.LateFinishWorkDay.Should().Be(16);
        r3.LateStartWorkDay.Should().Be(13);
        r3.TotalFloatDays.Should().Be(12);
        r3.FreeFloatDays.Should().Be(12);
        r3.IsCritical.Should().BeFalse();

        var r4 = result.TasksById[t4Id];
        r4.EarlyStartWorkDay.Should().Be(14);
        r4.EarlyFinishWorkDay.Should().Be(16);
        r4.TotalFloatDays.Should().Be(0);
        r4.IsCritical.Should().BeTrue();

        // CHAPTER_SUMMARY rollup checks
        var summary = result.TasksById[summaryId];
        summary.StartDate.Should().Be(r1.StartDate);
        summary.EndDate.Should().Be(r2.EndDate);
        summary.RoundingRemainderDays.Should().Be(0.900000m);
        summary.IsCritical.Should().BeTrue();
    }

    [Fact]
    public void CriticalPathScheduler_CycleInSubgraph_ThrowsWithExactCyclePath()
    {
        var calendar = new WorkCalendar(new DateOnly(2026, 6, 1), includeSaturdays: false);
        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        var id3 = Guid.NewGuid();
        var id4 = Guid.NewGuid();

        var tasks = new List<CpmTaskInput>
        {
            new(id1, "T01", ScheduleTaskLevel.Item, null, 2, 2m, 0m, 1, 1, "ALBANILERIA", false, default, default),
            new(id2, "T02", ScheduleTaskLevel.Item, null, 2, 2m, 0m, 1, 1, "ALBANILERIA", false, default, default),
            new(id3, "T03", ScheduleTaskLevel.Item, null, 2, 2m, 0m, 1, 1, "ALBANILERIA", false, default, default),
            new(id4, "T04", ScheduleTaskLevel.Item, null, 2, 2m, 0m, 1, 1, "ALBANILERIA", false, default, default)
        };

        var deps = new List<CpmDependencyInput>
        {
            new(id2, id1, ScheduleDependencyType.FS, 0),
            new(id3, id2, ScheduleDependencyType.FS, 0),
            new(id4, id3, ScheduleDependencyType.FS, 0),
            new(id2, id4, ScheduleDependencyType.FS, 0)
        };

        var act = () => CriticalPathScheduler.Calculate(tasks, deps, calendar);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*T02 -> T03 -> T04 -> T02*");
    }

    [Fact]
    public void CriticalPathScheduler_DailyWorkforceHistogram_SumsParallelTasksOfSameAndDifferentTrades()
    {
        var calendar = new WorkCalendar(new DateOnly(2026, 6, 1), includeSaturdays: false);
        var t1 = Guid.NewGuid();
        var t2 = Guid.NewGuid();
        var t3 = Guid.NewGuid();

        // T01 (ALBANILERIA, 3d, 1 Of + 1 Ay) & T02 (ALBANILERIA, 2d, 2 Of + 2 Ay) & T03 (ELECTRICIDAD, 2d, 1 Of + 0 Ay)
        // All start on workday 0 (Mon 2026-06-01)
        var tasks = new List<CpmTaskInput>
        {
            new(t1, "T01", ScheduleTaskLevel.Item, null, 3, 3m, 0m, 1, 1, "ALBANILERIA", false, default, default),
            new(t2, "T02", ScheduleTaskLevel.Item, null, 2, 2m, 0m, 2, 2, "ALBANILERIA", false, default, default),
            new(t3, "T03", ScheduleTaskLevel.Item, null, 2, 2m, 0m, 1, 0, "ELECTRICIDAD", false, default, default)
        };

        var result = CriticalPathScheduler.Calculate(tasks, [], calendar);

        result.DailyWorkforceHistogram.Should().HaveCount(3);

        // Day 1 & Day 2 (Mon 2026-06-01, Tue 2026-06-02): ALBANILERIA = 3 Of + 3 Ay, ELECTRICIDAD = 1 Of + 0 Ay -> Total 4 Of + 3 Ay = 7
        var day1 = result.DailyWorkforceHistogram[0];
        day1.Date.Should().Be(new DateOnly(2026, 6, 1));
        day1.TotalOfficials.Should().Be(4);
        day1.TotalHelpers.Should().Be(3);
        day1.TotalWorkers.Should().Be(7);
        day1.ByTrade.Should().ContainSingle(tr => tr.LaborTrade == "ALBANILERIA" && tr.Officials == 3 && tr.Helpers == 3);
        day1.ByTrade.Should().ContainSingle(tr => tr.LaborTrade == "ELECTRICIDAD" && tr.Officials == 1 && tr.Helpers == 0);

        // Day 3 (Wed 2026-06-03): only T01 active -> 1 Of + 1 Ay = 2
        var day3 = result.DailyWorkforceHistogram[2];
        day3.Date.Should().Be(new DateOnly(2026, 6, 3));
        day3.TotalOfficials.Should().Be(1);
        day3.TotalHelpers.Should().Be(1);
        day3.TotalWorkers.Should().Be(2);
    }
}
