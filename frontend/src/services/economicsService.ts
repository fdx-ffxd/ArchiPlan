import type { CalculatedBudgetTree } from '../types/budget';
import type {
  EconomicExportDocument,
  EconomicImportResult,
  ExchangeRateItem,
  IndexationResult,
  IndexationTargetScope,
  PriceIndexItem,
  PriceIndexType,
} from '../types/economics';
import { ApiError, apiRequest } from './apiClient';
import { loadStoredSession } from './sessionStorage';

export function fetchExchangeRates(params?: {
  baseCurrency?: string;
  quoteCurrency?: string;
  rateType?: string;
}): Promise<ExchangeRateItem[]> {
  const query = new URLSearchParams();
  if (params?.baseCurrency) {
    query.set('baseCurrency', params.baseCurrency);
  }
  if (params?.quoteCurrency) {
    query.set('quoteCurrency', params.quoteCurrency);
  }
  if (params?.rateType) {
    query.set('rateType', params.rateType);
  }
  const suffix = query.toString() ? `?${query.toString()}` : '';
  return apiRequest<ExchangeRateItem[]>(`/api/economics/exchange-rates${suffix}`, {
    method: 'GET',
  });
}

export function createExchangeRate(payload: {
  scope?: 'global' | 'tenant';
  baseCurrency: string;
  quoteCurrency: string;
  effectiveDate: string;
  rate: number;
  rateType: string;
  sourceNote: string | null;
}): Promise<ExchangeRateItem> {
  return apiRequest<ExchangeRateItem>('/api/economics/exchange-rates', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function assignVersionExchangeRate(
  projectId: string,
  versionId: string,
  exchangeRateId: string,
): Promise<CalculatedBudgetTree> {
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/exchange-rate`,
    {
      method: 'PUT',
      body: JSON.stringify({ exchangeRateId }),
    },
  );
}

export function fetchPriceIndices(indexType?: PriceIndexType): Promise<PriceIndexItem[]> {
  const suffix = indexType ? `?indexType=${encodeURIComponent(indexType)}` : '';
  return apiRequest<PriceIndexItem[]>(`/api/economics/indices${suffix}`, { method: 'GET' });
}

export function createPriceIndex(payload: {
  scope?: 'global' | 'tenant';
  indexType: PriceIndexType;
  periodYear: number;
  periodMonth: number;
  indexValue: number;
  monthlyVariationPercent: number | null;
  source: string;
}): Promise<PriceIndexItem> {
  return apiRequest<PriceIndexItem>('/api/economics/indices', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function evaluateOrApplyIndexation(
  projectId: string,
  versionId: string,
  payload: {
    indexType: PriceIndexType;
    basePeriodId: string;
    targetPeriodId: string;
    targetScope: IndexationTargetScope;
    dryRun: boolean;
  },
): Promise<IndexationResult> {
  return apiRequest<IndexationResult>(
    `/api/projects/${projectId}/versions/${versionId}/indexation`,
    {
      method: 'POST',
      body: JSON.stringify(payload),
    },
  );
}

export function exportEconomicsJson(scope?: 'global' | 'tenant'): Promise<EconomicExportDocument> {
  const suffix = scope ? `?scope=${encodeURIComponent(scope)}` : '';
  return apiRequest<EconomicExportDocument>(`/api/economics/export/json${suffix}`, {
    method: 'GET',
  });
}

export function importEconomicsJson(payload: {
  scope?: 'global' | 'tenant';
  dryRun: boolean;
  document: EconomicExportDocument;
}): Promise<EconomicImportResult> {
  return apiRequest<EconomicImportResult>('/api/economics/import/json', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export async function exportEconomicsSql(scope?: 'global' | 'tenant'): Promise<string> {
  const suffix = scope ? `?scope=${encodeURIComponent(scope)}` : '';
  const session = loadStoredSession();
  const headers = new Headers({ Accept: 'text/plain' });
  if (session?.accessToken) {
    headers.set('Authorization', `Bearer ${session.accessToken}`);
  }

  const response = await fetch(`/api/economics/export/sql${suffix}`, { method: 'GET', headers });
  if (!response.ok) {
    throw new ApiError(response.status, `Error HTTP ${response.status} al exportar SQL económico.`);
  }

  return response.text();
}

export function importEconomicsSql(payload: {
  scope?: 'global' | 'tenant';
  dryRun: boolean;
  sqlScript: string;
}): Promise<EconomicImportResult> {
  return apiRequest<EconomicImportResult>('/api/economics/import/sql-batch', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}
