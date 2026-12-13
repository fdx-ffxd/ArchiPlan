import type {
  CatalogChapter,
  CatalogImportResult,
  CatalogItem,
  CatalogItemResource,
  CatalogResource,
  CatalogResourceType,
  CatalogSubChapter,
  CatalogTemplateSummary,
  CatalogTemplateTree,
} from '../types/catalog';
import { ApiError, apiRequest } from './apiClient';
import { loadStoredSession } from './sessionStorage';

export function fetchCatalogTemplates(scope?: 'all' | 'global' | 'tenant'): Promise<CatalogTemplateSummary[]> {
  const query = scope ? `?scope=${encodeURIComponent(scope)}` : '';
  return apiRequest<CatalogTemplateSummary[]>(`/api/catalog/templates${query}`, { method: 'GET' });
}

export function fetchCatalogTemplateTree(
  templateId: string,
  search?: string,
): Promise<CatalogTemplateTree> {
  const query = search?.trim() ? `?search=${encodeURIComponent(search.trim())}` : '';
  return apiRequest<CatalogTemplateTree>(`/api/catalog/templates/${templateId}/tree${query}`, {
    method: 'GET',
  });
}

export function fetchCatalogResources(params?: {
  scope?: 'all' | 'global' | 'tenant';
  type?: CatalogResourceType;
  search?: string;
}): Promise<CatalogResource[]> {
  const qs = new URLSearchParams();
  if (params?.scope) {
    qs.set('scope', params.scope);
  }
  if (params?.type) {
    qs.set('type', params.type);
  }
  if (params?.search?.trim()) {
    qs.set('search', params.search.trim());
  }
  const suffix = qs.toString() ? `?${qs.toString()}` : '';
  return apiRequest<CatalogResource[]>(`/api/catalog/resources${suffix}`, { method: 'GET' });
}

export function createCatalogChapter(payload: {
  templateId: string;
  code: string | null;
  name: string;
  description: string | null;
  sortOrder: number;
}): Promise<CatalogChapter> {
  return apiRequest<CatalogChapter>('/api/catalog/chapters', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function updateCatalogChapter(
  id: string,
  payload: { name: string; description: string | null; sortOrder: number },
): Promise<CatalogChapter> {
  return apiRequest<CatalogChapter>(`/api/catalog/chapters/${id}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function createCatalogSubChapter(payload: {
  chapterId: string;
  code: string | null;
  name: string;
  description: string | null;
  sortOrder: number;
}): Promise<CatalogSubChapter> {
  return apiRequest<CatalogSubChapter>('/api/catalog/subchapters', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function updateCatalogSubChapter(
  id: string,
  payload: { name: string; description: string | null; sortOrder: number },
): Promise<CatalogSubChapter> {
  return apiRequest<CatalogSubChapter>(`/api/catalog/subchapters/${id}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function createCatalogItem(payload: {
  subChapterId: string;
  code: string | null;
  name: string;
  unit: string;
  technicalDescription: string;
  sortOrder: number;
  sourceReferenceCode?: string | null;
  laborTrade?: string | null;
  crewComposition?: string | null;
  standardLaborHoursPerUnit?: number | null;
  laborConditioningFactor?: number | null;
  laborConditioningNotes?: string | null;
  requiredEquipmentNotes?: string | null;
}): Promise<CatalogItem> {
  return apiRequest<CatalogItem>('/api/catalog/items', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function updateCatalogItem(
  id: string,
  payload: {
    name: string;
    unit: string;
    technicalDescription: string;
    sortOrder: number;
    sourceReferenceCode?: string | null;
    laborTrade?: string | null;
    crewComposition?: string | null;
    standardLaborHoursPerUnit?: number | null;
    laborConditioningFactor?: number | null;
    laborConditioningNotes?: string | null;
    requiredEquipmentNotes?: string | null;
  },
): Promise<CatalogItem> {
  return apiRequest<CatalogItem>(`/api/catalog/items/${id}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function upsertCatalogItemResource(
  itemId: string,
  payload: { catalogResourceId: string; yield: number; wastePercentage: number },
): Promise<CatalogItemResource> {
  return apiRequest<CatalogItemResource>(`/api/catalog/items/${itemId}/resources`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function deleteCatalogItemResource(itemId: string, itemResourceId: string): Promise<void> {
  return apiRequest<void>(`/api/catalog/items/${itemId}/resources/${itemResourceId}`, {
    method: 'DELETE',
  });
}

export function createCatalogResource(payload: {
  scope: 'global' | 'tenant';
  code: string | null;
  type: CatalogResourceType;
  name: string;
  unit: string;
  currencyCode: string;
  unitPrice: number;
  effectiveDate: string;
}): Promise<CatalogResource> {
  return apiRequest<CatalogResource>('/api/catalog/resources', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function updateCatalogResource(
  id: string,
  payload: {
    name: string;
    unit: string;
    currencyCode: string;
    unitPrice: number;
    effectiveDate: string;
  },
): Promise<CatalogResource> {
  return apiRequest<CatalogResource>(`/api/catalog/resources/${id}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function exportCatalogJson(scope?: 'global' | 'tenant'): Promise<unknown> {
  const query = scope ? `?scope=${encodeURIComponent(scope)}` : '';
  return apiRequest<unknown>(`/api/catalog/export/json${query}`, { method: 'GET' });
}

export function importCatalogJson(payload: {
  dryRun: boolean;
  scope: 'global' | 'tenant';
  document: unknown;
}): Promise<CatalogImportResult> {
  return apiRequest<CatalogImportResult>('/api/catalog/import/json', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export async function exportCatalogSql(scope?: 'global' | 'tenant'): Promise<string> {
  const query = scope ? `?scope=${encodeURIComponent(scope)}` : '';
  const session = loadStoredSession();
  const headers = new Headers({ Accept: 'text/plain' });
  if (session?.accessToken) {
    headers.set('Authorization', `Bearer ${session.accessToken}`);
  }

  const response = await fetch(`/api/catalog/export/sql${query}`, { method: 'GET', headers });
  if (!response.ok) {
    throw new ApiError(response.status, `Error HTTP ${response.status} al exportar SQL.`);
  }

  return response.text();
}

export function importCatalogSqlBatch(payload: {
  dryRun: boolean;
  scope: 'global' | 'tenant';
  sqlScript: string;
}): Promise<CatalogImportResult> {
  return apiRequest<CatalogImportResult>('/api/catalog/import/sql-batch', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}
