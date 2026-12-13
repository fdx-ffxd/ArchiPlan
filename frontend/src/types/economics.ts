export type PriceIndexType = 'IPC' | 'ICC';

export type IndexationTargetScope = 'ALL_LOCAL' | 'LABOR_ONLY' | 'MATERIALS_ONLY';

export interface ExchangeRateItem {
  id: string;
  scope: 'GLOBAL' | 'TENANT';
  baseCurrency: string;
  quoteCurrency: string;
  effectiveDate: string;
  rate: number;
  rateType: string;
  sourceNote: string | null;
  createdAtUtc: string;
}

export interface PriceIndexItem {
  id: string;
  scope: 'GLOBAL' | 'TENANT';
  indexType: PriceIndexType;
  periodYear: number;
  periodMonth: number;
  periodCode: string;
  indexValue: number;
  monthlyVariationPercent: number;
  source: string;
  createdAtUtc: string;
}

interface IndexationLineChange {
  itemId: string;
  itemCode: string;
  resourceId: string;
  resourceCode: string;
  resourceType: string;
  resourceName: string;
  currencyCode: string;
  oldUnitPrice: number;
  newUnitPrice: number;
  priceDelta: number;
}

export interface IndexationResult {
  indexType: PriceIndexType;
  basePeriodCode: string;
  baseIndexValue: number;
  targetPeriodCode: string;
  targetIndexValue: number;
  factor: number;
  targetScope: IndexationTargetScope;
  applied: boolean;
  affectedResourcesCount: number;
  skippedResourcesCount: number;
  baseCurrencyCode: string;
  secondaryCurrencyCode: string;
  oldDirectTotalPrimary: number;
  newDirectTotalPrimary: number;
  oldDirectTotalSecondary: number;
  newDirectTotalSecondary: number;
  deltaPrimary: number;
  deltaPercent: number;
  changes: IndexationLineChange[];
}

interface EconomicExportExchangeRateEntry {
  baseCurrency: string;
  quoteCurrency: string;
  effectiveDate: string;
  rate: number;
  rateType: string;
  sourceNote: string | null;
}

interface EconomicExportPriceIndexEntry {
  indexType: PriceIndexType;
  periodYear: number;
  periodMonth: number;
  indexValue: number;
  monthlyVariationPercent: number;
  source: string;
}

export interface EconomicExportDocument {
  schemaVersion: string;
  exportedAtUtc: string;
  scope: string;
  exchangeRates: EconomicExportExchangeRateEntry[];
  priceIndices: EconomicExportPriceIndexEntry[];
}

interface EconomicImportDiffEntry {
  entityKind: string;
  key: string;
  action: string;
  oldValue: number | null;
  newValue: number;
  detail: string;
}

export interface EconomicImportResult {
  applied: boolean;
  createdCount: number;
  updatedCount: number;
  unchangedCount: number;
  changes: EconomicImportDiffEntry[];
}
