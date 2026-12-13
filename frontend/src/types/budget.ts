import type { CatalogResourceType, LaborTradeCode } from './catalog';
import type { BudgetVersionStatus, BudgetVersionType } from './projects';

export type CurrencyDisplayMode = 'LOCAL' | 'FOREIGN' | 'DUAL';

export interface CalculatedApuLine {
  id: string;
  sourceCatalogResourceId: string | null;
  resourceCode: string;
  resourceType: CatalogResourceType;
  resourceName: string;
  unit: string;
  currencyCode: string;
  nativeUnitPrice: number;
  unitPriceInBaseCurrency: number;
  unitPriceInSecondaryCurrency: number;
  consumptionPerUnit: number;
  theoreticalWastePercent: number;
  effectiveQuantity: number;
  lineDirectCost: number;
  lineDirectCostSecondary: number;
}

export interface CalculatedItem {
  id: string;
  subChapterId: string;
  sourceCatalogItemId: string | null;
  code: string;
  name: string;
  unit: string;
  takeoffQuantity: number;
  technicalDescription: string;
  sortOrder: number;
  materialsUnitCost: number;
  laborUnitCost: number;
  equipmentUnitCost: number;
  subcontractUnitCost: number;
  itemDirectUnitCost: number;
  itemDirectUnitCostSecondary: number;
  itemDirectTotal: number;
  itemDirectTotalSecondary: number;
  incidencePercent: number;
  lines: CalculatedApuLine[];
  sourceReferenceCode?: string | null;
  laborTrade?: LaborTradeCode | string;
  crewComposition?: string;
  standardLaborHoursPerUnit?: number;
  laborConditioningFactor?: number;
  effectiveLaborHoursPerUnit?: number;
  laborConditioningNotes?: string;
  requiredEquipmentNotes?: string;
}

export interface CalculatedSubChapter {
  id: string;
  chapterId: string;
  code: string;
  name: string;
  description: string | null;
  sortOrder: number;
  subChapterDirectTotal: number;
  subChapterDirectTotalSecondary: number;
  incidencePercent: number;
  items: CalculatedItem[];
}

export interface CalculatedChapter {
  id: string;
  budgetVersionId: string;
  code: string;
  name: string;
  description: string | null;
  sortOrder: number;
  chapterDirectTotal: number;
  chapterDirectTotalSecondary: number;
  incidencePercent: number;
  subChapters: CalculatedSubChapter[];
}

export interface CalculatedBudgetTree {
  budgetVersionId: string;
  projectId: string;
  versionCode: string;
  type: BudgetVersionType;
  status: BudgetVersionStatus;
  baseCurrencyCode: string;
  secondaryCurrencyCode: string;
  displayCurrencyCode: string;
  exchangeRateId: string | null;
  appliedExchangeRateValue: number;
  appliedExchangeRateDate: string;
  appliedExchangeRateType: string;
  appliedExchangeRateSourceNote: string | null;
  materialsDirectTotal: number;
  laborDirectTotal: number;
  equipmentDirectTotal: number;
  subcontractDirectTotal: number;
  projectDirectTotal: number;
  totalPrimaryCurrency: number;
  totalSecondaryCurrency: number;
  materialsDirectTotalSecondary: number;
  laborDirectTotalSecondary: number;
  equipmentDirectTotalSecondary: number;
  subcontractDirectTotalSecondary: number;
  chapters: CalculatedChapter[];
}

interface ImportCatalogItemSelection {
  catalogItemId: string;
  initialQuantity?: number | null;
}

export interface ImportFromCatalogRequest {
  templateCode?: string | null;
  chapterIds?: string[] | null;
  subChapterIds?: string[] | null;
  items?: ImportCatalogItemSelection[] | null;
}

export interface ImportFromCatalogResult {
  importedChaptersCount: number;
  importedSubChaptersCount: number;
  importedItemsCount: number;
  importedResourcesCount: number;
  reusedChaptersCount: number;
  reusedSubChaptersCount: number;
  totalDirectPrimary: number;
  totalIndirectPrimary: number;
  totalFeesAndContributionsPrimary: number;
  grandTotalPrimary: number;
  tree: CalculatedBudgetTree;
}
