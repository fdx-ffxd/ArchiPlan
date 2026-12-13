namespace ArchBudget.Application.Planning;

public sealed record BudgetLinkOptionDto(
    string Level,
    Guid EntityId,
    string Code,
    string Name,
    decimal DirectAmountPrimary,
    decimal DirectAmountSecondary);

public sealed record ScheduleTaskDependencyDto(
    Guid Id,
    Guid TaskId,
    Guid PredecessorTaskId,
    string PredecessorTaskCode,
    string DependencyType,
    int LagDays,
    bool IsFromTemplate,
    bool IsManualOverride);

public sealed record ScheduleTaskDependencyInput(
    Guid PredecessorTaskId,
    string? DependencyType = "FS",
    int LagDays = 0,
    bool IsFromTemplate = false,
    bool IsManualOverride = true);

public sealed record UpdateTaskDependenciesRequest(
    IReadOnlyList<ScheduleTaskDependencyInput> Dependencies);

public sealed record ProjectWorkHolidayDto(
    Guid Id,
    Guid ProjectId,
    DateOnly HolidayDate,
    string Description);

public sealed record CreateProjectWorkHolidayRequest(
    DateOnly HolidayDate,
    string Description);

public sealed record UpdateWorkCalendarRequest(
    decimal WorkdayHours,
    bool IncludeSaturdays,
    DateOnly? ProjectStartDate,
    IReadOnlyList<CreateProjectWorkHolidayRequest>? Holidays = null);

public sealed record UpdateTaskCrewRequest(
    int AssignedOfficials,
    int AssignedHelpers,
    bool? IsManualDateOverride = null,
    bool ApplyRecommendedCrew = false);

public sealed record DailyTradeWorkforceDto(
    string LaborTrade,
    int Officials,
    int Helpers,
    int TotalWorkers);

public sealed record DailyWorkforcePointDto(
    DateOnly Date,
    int TotalOfficials,
    int TotalHelpers,
    int TotalWorkers,
    IReadOnlyList<DailyTradeWorkforceDto> ByTrade);

public sealed record ScheduleTaskDto(
    Guid Id,
    string TaskCode,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    int DurationDays,
    decimal ManualProgressPercent,
    decimal CertifiedProgressPercent,
    decimal EffectiveProgressPercent,
    Guid? ProjectChapterId,
    Guid? ProjectSubChapterId,
    Guid? ProjectItemId,
    string? LinkedBudgetLevel,
    string? LinkedBudgetCode,
    string? LinkedBudgetName,
    decimal LinkedBudgetAmountPrimary,
    decimal LinkedBudgetAmountSecondary,
    Guid? PredecessorTaskId,
    string? PredecessorTaskCode,
    int SortOrder,
    string TaskLevel = "ITEM",
    Guid? ParentSummaryTaskId = null,
    int AssignedOfficials = 0,
    int AssignedHelpers = 0,
    decimal RawDurationDays = 0m,
    int ScheduledDurationDays = 0,
    decimal RoundingRemainderDays = 0m,
    int EarlyStartWorkDay = 0,
    int EarlyFinishWorkDay = 0,
    int LateStartWorkDay = 0,
    int LateFinishWorkDay = 0,
    int TotalFloatDays = 0,
    int FreeFloatDays = 0,
    bool IsCritical = false,
    bool IsManualDateOverride = false,
    bool IsOverSaturated = false,
    bool IsCrewImbalanced = false,
    IReadOnlyList<ScheduleTaskDependencyDto>? Dependencies = null,
    decimal LaborCostDeltaBase = 0m,
    decimal LaborCostDeltaSecondary = 0m,
    string? LaborTrade = null,
    int DefaultOfficials = 0,
    int DefaultHelpers = 0,
    int RecommendedMaxCrews = 0,
    int TechnicalLagDays = 0,
    decimal OfficialHoursPerUnit = 0m,
    decimal HelperHoursPerUnit = 0m,
    decimal LaborConditioningFactor = 1.000000m,
    string ProductivitySourceReference = "",
    decimal ItemQuantity = 0m,
    string ItemUnit = "");

public sealed record GanttChartDto(
    Guid ProjectId,
    Guid BudgetVersionId,
    string VersionCode,
    string BaseCurrencyCode,
    string SecondaryCurrencyCode,
    decimal BudgetDirectTotalPrimary,
    decimal ScheduledTotalPrimary,
    DateOnly? ProjectStartDate,
    DateOnly? ProjectEndDate,
    int TotalDurationDays,
    IReadOnlyList<ScheduleTaskDto> Tasks,
    IReadOnlyList<BudgetLinkOptionDto> BudgetLinks,
    decimal WorkdayHours = 8.0000m,
    bool IncludeSaturdays = false,
    IReadOnlyList<ProjectWorkHolidayDto>? Holidays = null,
    IReadOnlyList<string>? CriticalPathTaskCodes = null,
    IReadOnlyList<DailyWorkforcePointDto>? DailyWorkforceHistogram = null,
    decimal LaborCostDeltaBase = 0m,
    decimal LaborCostDeltaSecondary = 0m,
    int TotalWorkingDays = 0,
    int TotalCalendarDays = 0,
    decimal TotalRoundingSlackDays = 0m,
    int CriticalTaskCount = 0,
    int PeakOfficials = 0,
    int PeakHelpers = 0,
    int OverSaturatedTaskCount = 0,
    int ImbalancedCrewTaskCount = 0,
    int DurationDeltaWorkingDays = 0);

public sealed record CreateScheduleTaskRequest(
    string? TaskCode,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal ProgressPercent,
    Guid? ProjectChapterId,
    Guid? ProjectSubChapterId,
    Guid? ProjectItemId,
    Guid? PredecessorTaskId,
    int? SortOrder,
    string? TaskLevel = null,
    Guid? ParentSummaryTaskId = null,
    int? AssignedOfficials = null,
    int? AssignedHelpers = null,
    bool? IsManualDateOverride = null,
    IReadOnlyList<ScheduleTaskDependencyInput>? Dependencies = null);

public sealed record UpdateScheduleTaskRequest(
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal ProgressPercent,
    Guid? ProjectChapterId,
    Guid? ProjectSubChapterId,
    Guid? ProjectItemId,
    Guid? PredecessorTaskId,
    int? SortOrder,
    string? TaskLevel = null,
    Guid? ParentSummaryTaskId = null,
    int? AssignedOfficials = null,
    int? AssignedHelpers = null,
    bool? IsManualDateOverride = null,
    IReadOnlyList<ScheduleTaskDependencyInput>? Dependencies = null);

public sealed record AutoGenerateGanttRequest(
    DateOnly StartDate,
    string? Level = "CHAPTER_WITH_ITEMS",
    int DefaultDurationDays = 10,
    bool SyncLaborToApu = false,
    bool ReplaceExisting = false);

public sealed record InvestmentCurvePointDto(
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

public sealed record InvestmentCurveDto(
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
    IReadOnlyList<InvestmentCurvePointDto> Points);
