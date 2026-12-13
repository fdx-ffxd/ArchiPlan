import type {
  CalculatedBudgetTree,
  ImportFromCatalogRequest,
  ImportFromCatalogResult,
} from '../types/budget';
import type { CatalogResourceType } from '../types/catalog';
import { apiRequest } from './apiClient';

export function fetchCalculatedBudgetTree(
  projectId: string,
  versionId: string,
  displayCurrency?: string,
): Promise<CalculatedBudgetTree> {
  const query = displayCurrency
    ? `?displayCurrency=${encodeURIComponent(displayCurrency)}`
    : '';
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/tree${query}`,
    { method: 'GET' },
  );
}

export function createBudgetChapter(
  projectId: string,
  versionId: string,
  payload: { code: string | null; name: string; description: string | null; sortOrder: number },
): Promise<CalculatedBudgetTree> {
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/chapters`,
    { method: 'POST', body: JSON.stringify(payload) },
  );
}

export function updateBudgetChapter(
  projectId: string,
  versionId: string,
  chapterId: string,
  payload: { name: string; description: string | null; sortOrder: number },
): Promise<CalculatedBudgetTree> {
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/chapters/${chapterId}`,
    { method: 'PUT', body: JSON.stringify(payload) },
  );
}

export function deleteBudgetChapter(
  projectId: string,
  versionId: string,
  chapterId: string,
): Promise<CalculatedBudgetTree> {
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/chapters/${chapterId}`,
    { method: 'DELETE' },
  );
}

export function createBudgetSubChapter(
  projectId: string,
  versionId: string,
  chapterId: string,
  payload: { code: string | null; name: string; description: string | null; sortOrder: number },
): Promise<CalculatedBudgetTree> {
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/chapters/${chapterId}/subchapters`,
    { method: 'POST', body: JSON.stringify(payload) },
  );
}

export function updateBudgetSubChapter(
  projectId: string,
  versionId: string,
  subChapterId: string,
  payload: { name: string; description: string | null; sortOrder: number },
): Promise<CalculatedBudgetTree> {
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/subchapters/${subChapterId}`,
    { method: 'PUT', body: JSON.stringify(payload) },
  );
}

export function deleteBudgetSubChapter(
  projectId: string,
  versionId: string,
  subChapterId: string,
): Promise<CalculatedBudgetTree> {
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/subchapters/${subChapterId}`,
    { method: 'DELETE' },
  );
}

export function createBudgetItem(
  projectId: string,
  versionId: string,
  subChapterId: string,
  payload: {
    code: string | null;
    name: string;
    unit: string;
    quantity: number;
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
): Promise<CalculatedBudgetTree> {
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/subchapters/${subChapterId}/items`,
    { method: 'POST', body: JSON.stringify(payload) },
  );
}

export function updateBudgetItem(
  projectId: string,
  versionId: string,
  itemId: string,
  payload: {
    code: string | null;
    name: string;
    unit: string;
    quantity: number;
    technicalDescription: string;
    sourceReferenceCode?: string | null;
    laborTrade?: string | null;
    crewComposition?: string | null;
    standardLaborHoursPerUnit?: number | null;
    laborConditioningFactor?: number | null;
    laborConditioningNotes?: string | null;
    requiredEquipmentNotes?: string | null;
  },
): Promise<CalculatedBudgetTree> {
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/items/${itemId}`,
    { method: 'PUT', body: JSON.stringify(payload) },
  );
}

export function deleteBudgetItem(
  projectId: string,
  versionId: string,
  itemId: string,
): Promise<CalculatedBudgetTree> {
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/items/${itemId}`,
    { method: 'DELETE' },
  );
}

export function addBudgetItemResource(
  projectId: string,
  versionId: string,
  itemId: string,
  payload: {
    catalogResourceId: string | null;
    resourceCode: string | null;
    resourceType: CatalogResourceType | null;
    resourceName: string | null;
    unit: string | null;
    currencyCode: string | null;
    unitPrice: number | null;
    consumptionPerUnit: number;
    theoreticalWastePercent: number;
  },
): Promise<CalculatedBudgetTree> {
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/items/${itemId}/resources`,
    { method: 'POST', body: JSON.stringify(payload) },
  );
}

export function updateBudgetItemResource(
  projectId: string,
  versionId: string,
  itemId: string,
  resourceId: string,
  payload: {
    resourceName: string;
    unit: string;
    currencyCode: string;
    unitPrice: number;
    yield: number;
    wastePercentage: number;
  },
): Promise<CalculatedBudgetTree> {
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/items/${itemId}/resources/${resourceId}`,
    { method: 'PUT', body: JSON.stringify(payload) },
  );
}

export function deleteBudgetItemResource(
  projectId: string,
  versionId: string,
  itemId: string,
  resourceId: string,
): Promise<CalculatedBudgetTree> {
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/items/${itemId}/resources/${resourceId}`,
    { method: 'DELETE' },
  );
}

export function importFromCatalog(
  projectId: string,
  versionId: string,
  payload: ImportFromCatalogRequest,
): Promise<ImportFromCatalogResult> {
  return apiRequest<ImportFromCatalogResult>(
    `/api/projects/${projectId}/versions/${versionId}/import-from-catalog`,
    { method: 'POST', body: JSON.stringify(payload) },
  );
}

export function syncBudgetItemLaborHours(
  projectId: string,
  versionId: string,
  itemId: string,
  resourceId?: string | null,
): Promise<CalculatedBudgetTree> {
  return apiRequest<CalculatedBudgetTree>(
    `/api/projects/${projectId}/versions/${versionId}/items/${itemId}/sync-labor-hours`,
    {
      method: 'POST',
      body: JSON.stringify({ resourceId: resourceId ?? null }),
    },
  );
}
