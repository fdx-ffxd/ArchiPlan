import type { BudgetVersionStatus } from './projects';

export type ExecutionExpenseCategory =
  | 'MATERIAL'
  | 'MANO_DE_OBRA'
  | 'EQUIPO'
  | 'SUBCONTRATO'
  | 'ITEM_GLOBAL';

export type VarianceStatus = 'SOBRECOSTO' | 'EN_PRESUPUESTO' | 'AHORRO' | 'SIN_EJECUCION';

export interface ActualExecutionExpense {
  id: string;
  projectId: string;
  budgetVersionId: string;
  projectItemId: string;
  projectItemResourceId: string | null;
  paymentDate: string;
  supplierId: string | null;
  supplierName: string | null;
  invoiceNumber: string | null;
  actualQuantity: number;
  paidAmount: number;
  currencyCode: string;
  appliedExchangeRate: number;
  category: ExecutionExpenseCategory;
  notes: string | null;
  createdAtUtc: string;
}

interface ResourceWasteVariance {
  itemId: string;
  itemCode: string;
  resourceId: string;
  resourceCode: string;
  resourceType: string;
  resourceName: string;
  unit: string;
  theoreticalNetQuantity: number;
  theoreticalWasteQuantity: number;
  theoreticalGrossQuantity: number;
  theoreticalWastePercent: number;
  actualConsumedQuantity: number;
  actualWasteQuantity: number;
  actualWastePercent: number;
  excessWasteDeviation: number;
  budgetedUnitPriceBase: number;
  actualUnitPriceBase: number;
  budgetedResourceCostPrimary: number;
  actualPaidResourcePrimary: number;
  excessWasteEconomicImpactPrimary: number;
  excessWasteEconomicImpactSecondary: number;
}

interface ItemVariance {
  itemId: string;
  code: string;
  name: string;
  unit: string;
  takeoffQuantity: number;
  budgetedAmountPrimary: number;
  budgetedAmountSecondary: number;
  actualPaidAmountPrimary: number;
  actualPaidAmountSecondary: number;
  economicVariancePrimary: number;
  economicVarianceSecondary: number;
  economicVariancePercent: number;
  varianceStatus: VarianceStatus;
  expenseCount: number;
  resourceWasteVariances: ResourceWasteVariance[];
}

interface SubChapterVariance {
  subChapterId: string;
  code: string;
  name: string;
  budgetedAmountPrimary: number;
  budgetedAmountSecondary: number;
  actualPaidAmountPrimary: number;
  actualPaidAmountSecondary: number;
  economicVariancePrimary: number;
  economicVarianceSecondary: number;
  economicVariancePercent: number;
  varianceStatus: VarianceStatus;
  items: ItemVariance[];
}

interface ChapterVariance {
  chapterId: string;
  code: string;
  name: string;
  budgetedAmountPrimary: number;
  budgetedAmountSecondary: number;
  actualPaidAmountPrimary: number;
  actualPaidAmountSecondary: number;
  economicVariancePrimary: number;
  economicVarianceSecondary: number;
  economicVariancePercent: number;
  varianceStatus: VarianceStatus;
  subChapters: SubChapterVariance[];
}

export interface ProjectVarianceReport {
  projectId: string;
  budgetVersionId: string;
  versionCode: string;
  status: BudgetVersionStatus;
  baseCurrencyCode: string;
  secondaryCurrencyCode: string;
  appliedExchangeRateValue: number;
  appliedExchangeRateDate: string;
  budgetedTotalPrimary: number;
  budgetedTotalSecondary: number;
  actualPaidTotalPrimary: number;
  actualPaidTotalSecondary: number;
  economicVariancePrimary: number;
  economicVarianceSecondary: number;
  economicVariancePercent: number;
  varianceStatus: VarianceStatus;
  totalExcessWasteImpactPrimary: number;
  totalExcessWasteImpactSecondary: number;
  totalExpensesCount: number;
  chapters: ChapterVariance[];
  allResourceWasteVariances: ResourceWasteVariance[];
}
