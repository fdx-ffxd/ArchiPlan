export type PlanningSubView = 'gantt' | 'histogram' | 'curve';
export type GanttDetailLevel = 'CHAPTERS' | 'ITEMS';
export type CurveCurrencyMode = 'BASE' | 'SECONDARY';
export type CurveIndexType = 'NONE' | 'IPC' | 'ICC';
export type ScheduleDependencyType = 'FS' | 'SS' | 'FF';
export type ScheduleTaskLevel = 'CHAPTER_SUMMARY' | 'ITEM';
export type AutoGenerateMode = 'CHAPTER_WITH_ITEMS' | 'CHAPTER_ONLY' | 'CHAPTERS' | 'ITEMS';

export interface BudgetLinkOption {
  level: 'CHAPTER' | 'SUBCHAPTER' | 'ITEM';
  entityId: string;
  code: string;
  name: string;
  directAmountPrimary: number;
  directAmountSecondary: number;
}

export interface ScheduleTaskDependency {
  id: string;
  taskId: string;
  predecessorTaskId: string;
  predecessorTaskCode: string;
  dependencyType: ScheduleDependencyType;
  lagDays: number;
  isFromTemplate: boolean;
  isManualOverride: boolean;
}

export interface ScheduleTaskDependencyInput {
  predecessorTaskId: string;
  dependencyType: ScheduleDependencyType;
  lagDays: number;
  isFromTemplate?: boolean;
  isManualOverride?: boolean;
}

export interface ProjectWorkHoliday {
  id: string;
  projectId: string;
  holidayDate: string;
  description: string;
}

export interface CreateProjectWorkHolidayRequest {
  holidayDate: string;
  description: string;
}

export interface UpdateWorkCalendarRequest {
  workdayHours: number;
  includeSaturdays: boolean;
  projectStartDate: string | null;
  holidays?: CreateProjectWorkHolidayRequest[] | null;
}

export interface UpdateTaskCrewRequest {
  assignedOfficials: number;
  assignedHelpers: number;
  isManualDateOverride?: boolean | null;
  applyRecommendedCrew?: boolean;
}

export interface UpdateTaskDependenciesRequest {
  dependencies: ScheduleTaskDependencyInput[];
}

export interface DailyTradeWorkforce {
  laborTrade: string;
  officials: number;
  helpers: number;
  totalWorkers: number;
}

export interface DailyWorkforcePoint {
  date: string;
  totalOfficials: number;
  totalHelpers: number;
  totalWorkers: number;
  byTrade: DailyTradeWorkforce[];
}

export interface ScheduleTask {
  id: string;
  taskCode: string;
  name: string;
  startDate: string;
  endDate: string;
  durationDays: number;
  manualProgressPercent: number;
  certifiedProgressPercent: number;
  effectiveProgressPercent: number;
  projectChapterId: string | null;
  projectSubChapterId: string | null;
  projectItemId: string | null;
  linkedBudgetLevel: string | null;
  linkedBudgetCode: string | null;
  linkedBudgetName: string | null;
  linkedBudgetAmountPrimary: number;
  linkedBudgetAmountSecondary: number;
  predecessorTaskId: string | null;
  predecessorTaskCode: string | null;
  sortOrder: number;
  taskLevel?: ScheduleTaskLevel;
  parentSummaryTaskId?: string | null;
  assignedOfficials?: number;
  assignedHelpers?: number;
  rawDurationDays?: number;
  scheduledDurationDays?: number;
  roundingRemainderDays?: number;
  earlyStartWorkDay?: number;
  earlyFinishWorkDay?: number;
  lateStartWorkDay?: number;
  lateFinishWorkDay?: number;
  totalFloatDays?: number;
  freeFloatDays?: number;
  isCritical?: boolean;
  isManualDateOverride?: boolean;
  isOverSaturated?: boolean;
  isCrewImbalanced?: boolean;
  dependencies?: ScheduleTaskDependency[];
  laborCostDeltaBase?: number;
  laborCostDeltaSecondary?: number;
  laborTrade?: string | null;
  defaultOfficials?: number;
  defaultHelpers?: number;
  recommendedMaxCrews?: number;
  technicalLagDays?: number;
  officialHoursPerUnit?: number;
  helperHoursPerUnit?: number;
  laborConditioningFactor?: number;
  productivitySourceReference?: string;
  itemQuantity?: number;
  itemUnit?: string;
}

export interface GanttChart {
  projectId: string;
  budgetVersionId: string;
  versionCode: string;
  baseCurrencyCode: string;
  secondaryCurrencyCode: string;
  budgetDirectTotalPrimary: number;
  scheduledTotalPrimary: number;
  projectStartDate: string | null;
  projectEndDate: string | null;
  totalDurationDays: number;
  tasks: ScheduleTask[];
  budgetLinks: BudgetLinkOption[];
  workdayHours?: number;
  includeSaturdays?: boolean;
  holidays?: ProjectWorkHoliday[];
  criticalPathTaskCodes?: string[];
  dailyWorkforceHistogram?: DailyWorkforcePoint[];
  laborCostDeltaBase?: number;
  laborCostDeltaSecondary?: number;
  totalWorkingDays?: number;
  totalCalendarDays?: number;
  totalRoundingSlackDays?: number;
  criticalTaskCount?: number;
  peakOfficials?: number;
  peakHelpers?: number;
  overSaturatedTaskCount?: number;
  imbalancedCrewTaskCount?: number;
  durationDeltaWorkingDays?: number;
}

export interface CreateScheduleTaskRequest {
  taskCode?: string | null;
  name: string;
  startDate: string;
  endDate: string;
  progressPercent: number;
  projectChapterId?: string | null;
  projectSubChapterId?: string | null;
  projectItemId?: string | null;
  predecessorTaskId?: string | null;
  sortOrder?: number | null;
  taskLevel?: ScheduleTaskLevel | null;
  parentSummaryTaskId?: string | null;
  assignedOfficials?: number | null;
  assignedHelpers?: number | null;
  isManualDateOverride?: boolean | null;
  dependencies?: ScheduleTaskDependencyInput[] | null;
}

export interface UpdateScheduleTaskRequest {
  name: string;
  startDate: string;
  endDate: string;
  progressPercent: number;
  projectChapterId?: string | null;
  projectSubChapterId?: string | null;
  projectItemId?: string | null;
  predecessorTaskId?: string | null;
  sortOrder?: number | null;
  taskLevel?: ScheduleTaskLevel | null;
  parentSummaryTaskId?: string | null;
  assignedOfficials?: number | null;
  assignedHelpers?: number | null;
  isManualDateOverride?: boolean | null;
  dependencies?: ScheduleTaskDependencyInput[] | null;
}

export interface AutoGenerateGanttRequest {
  startDate: string;
  level: AutoGenerateMode;
  defaultDurationDays: number;
  syncLaborToApu?: boolean;
  replaceExisting?: boolean;
}

export interface InvestmentCurvePoint {
  periodCode: string;
  year: number;
  month: number;
  indexFactorApplied: number;
  plannedMonthly: number;
  plannedCumulative: number;
  plannedAdjustedMonthly: number;
  plannedAdjustedCumulative: number;
  certifiedMonthly: number;
  certifiedCumulative: number;
  actualPaidMonthly: number;
  actualPaidCumulative: number;
  certifiedVsPlannedVariance: number;
  actualVsPlannedVariance: number;
  actualVsCertifiedVariance: number;
}

export interface InvestmentCurve {
  projectId: string;
  budgetVersionId: string;
  versionCode: string;
  currencyMode: CurveCurrencyMode;
  currencyCode: string;
  indexType: CurveIndexType;
  baseIndexPeriodCode: string | null;
  appliedExchangeRateValue: number;
  appliedExchangeRateDate: string;
  budgetDirectTotal: number;
  scheduledPlannedTotal: number;
  unscheduledBudgetAmount: number;
  plannedAdjustedTotal: number;
  certifiedTotal: number;
  actualPaidTotal: number;
  points: InvestmentCurvePoint[];
}
