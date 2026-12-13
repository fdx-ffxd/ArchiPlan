import type { CalculatedBudgetTree } from './budget';
import type { BudgetVersionStatus, BudgetVersionType } from './projects';

export type BudgetViewMode = 'PROFESSIONAL' | 'CLIENT';

export type IndirectCostCategory =
  | 'GASTOS_GENERALES'
  | 'BENEFICIO'
  | 'IMPREVISTOS'
  | 'IMPUESTOS'
  | 'FINANCIEROS'
  | 'OTROS';

export type IndirectCostCalculationMode =
  | 'PERCENTAGE_OF_DIRECT'
  | 'PERCENTAGE_OF_SUBTOTAL'
  | 'FIXED_AMOUNT';

export type FeeCalculationMode = 'PERCENTAGE' | 'FIXED_GLOBAL';
export type FeeCalculationBase = 'DIRECT_COST' | 'DIRECT_PLUS_INDIRECT';
export type ContributionCalculationMode =
  | 'PERCENTAGE_OF_FEES'
  | 'PERCENTAGE_OF_WORK'
  | 'FIXED_GLOBAL';

export interface IndirectCostItem {
  id: string;
  code: string;
  category: IndirectCostCategory;
  description: string;
  calculationMode: IndirectCostCalculationMode;
  value: number;
  applicationOrder: number;
  baseAmountAppliedPrimary: number;
  calculatedAmountPrimary: number;
  calculatedAmountSecondary: number;
  cumulativeSubtotalAfterPrimary: number;
}

export interface ProfessionalFeeConfig {
  feeMode: FeeCalculationMode;
  feeBase: FeeCalculationBase;
  feeValue: number;
  pensionContributionMode: ContributionCalculationMode;
  pensionContributionValue: number;
  collegeContributionMode: ContributionCalculationMode;
  collegeContributionValue: number;
  clientGlobalIndirectLabel: string;
  showFeesAndContributionsInClientView: boolean;
}

export interface ProfessionalBudgetSummary {
  directBudget: CalculatedBudgetTree;
  indirectCostItems: IndirectCostItem[];
  feeConfig: ProfessionalFeeConfig;
  directTotalPrimary: number;
  directTotalSecondary: number;
  indirectTotalPrimary: number;
  indirectTotalSecondary: number;
  workSubtotalPrimary: number;
  workSubtotalSecondary: number;
  professionalFeesPrimary: number;
  professionalFeesSecondary: number;
  pensionContributionPrimary: number;
  pensionContributionSecondary: number;
  collegeContributionPrimary: number;
  collegeContributionSecondary: number;
  totalFeesAndContributionsPrimary: number;
  totalFeesAndContributionsSecondary: number;
  grandTotalPrimary: number;
  grandTotalSecondary: number;
}

interface ClientBudgetItem {
  id: string;
  code: string;
  name: string;
  unit: string;
  takeoffQuantity: number;
  technicalDescription: string;
  unitPricePrimary: number;
  unitPriceSecondary: number;
  subtotalPrimary: number;
  subtotalSecondary: number;
  incidencePercent: number;
}

interface ClientBudgetSubChapter {
  id: string;
  code: string;
  name: string;
  description: string | null;
  subtotalPrimary: number;
  subtotalSecondary: number;
  incidencePercent: number;
  items: ClientBudgetItem[];
}

interface ClientBudgetChapter {
  id: string;
  code: string;
  name: string;
  description: string | null;
  subtotalPrimary: number;
  subtotalSecondary: number;
  incidencePercent: number;
  subChapters: ClientBudgetSubChapter[];
}

interface ClientGlobalIndirectCostItem {
  code: string;
  label: string;
  amountPrimary: number;
  amountSecondary: number;
  incidencePercent: number;
}

interface ClientFeesAndContributions {
  professionalFeesPrimary: number;
  professionalFeesSecondary: number;
  pensionContributionPrimary: number;
  pensionContributionSecondary: number;
  collegeContributionPrimary: number;
  collegeContributionSecondary: number;
  totalPrimary: number;
  totalSecondary: number;
}

export interface ClientBudgetSummary {
  budgetVersionId: string;
  projectId: string;
  versionCode: string;
  type: BudgetVersionType;
  status: BudgetVersionStatus;
  baseCurrencyCode: string;
  secondaryCurrencyCode: string;
  displayCurrencyCode: string;
  appliedExchangeRateValue: number;
  appliedExchangeRateDate: string;
  appliedExchangeRateType: string;
  directWorkTotalPrimary: number;
  directWorkTotalSecondary: number;
  globalIndirectCostItem: ClientGlobalIndirectCostItem;
  workSubtotalPrimary: number;
  workSubtotalSecondary: number;
  feesAndContributions: ClientFeesAndContributions | null;
  clientGrandTotalPrimary: number;
  clientGrandTotalSecondary: number;
  chapters: ClientBudgetChapter[];
}
