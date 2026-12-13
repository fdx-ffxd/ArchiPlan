import type {
  BudgetVersionDetail,
  CatalogPriceSyncResult,
  ProjectDetail,
  ProjectSummary,
  StudioProfile,
} from '../types/projects';
import { ApiError, apiRequest } from './apiClient';
import { loadStoredSession } from './sessionStorage';

export function fetchStudioProfile(): Promise<StudioProfile> {
  return apiRequest<StudioProfile>('/api/studio/profile', { method: 'GET' });
}

export function updateStudioProfile(payload: {
  studioName: string;
  professionalLicense: string | null;
  address: string | null;
  phone: string | null;
  email: string | null;
  defaultPaymentTerms: string | null;
  defaultExclusions: string | null;
  defaultFooterText: string | null;
}): Promise<StudioProfile> {
  return apiRequest<StudioProfile>('/api/studio/profile', {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export async function uploadStudioLogo(file: File): Promise<StudioProfile> {
  const formData = new FormData();
  formData.append('file', file);

  const session = loadStoredSession();
  const headers = new Headers({ Accept: 'application/json' });
  if (session?.accessToken) {
    headers.set('Authorization', `Bearer ${session.accessToken}`);
  }

  const response = await fetch('/api/studio/profile/logo', {
    method: 'POST',
    headers,
    body: formData,
  });

  if (!response.ok) {
    let message = `Error HTTP ${response.status} al subir el logotipo.`;
    try {
      const body = (await response.json()) as { error?: string };
      if (body.error) {
        message = body.error;
      }
    } catch {
      // ignore non-json
    }
    throw new ApiError(response.status, message);
  }

  return (await response.json()) as StudioProfile;
}

export function fetchProjects(): Promise<ProjectSummary[]> {
  return apiRequest<ProjectSummary[]>('/api/projects', { method: 'GET' });
}

export function fetchProjectDetail(projectId: string, versionId?: string): Promise<ProjectDetail> {
  const query = versionId ? `?versionId=${encodeURIComponent(versionId)}` : '';
  return apiRequest<ProjectDetail>(`/api/projects/${projectId}${query}`, { method: 'GET' });
}

export function createProject(payload: {
  name: string;
  location: string;
  coveredAreaM2: number;
  semiCoveredAreaM2: number;
  clientName: string;
  clientTaxId: string | null;
  clientAddress: string | null;
  clientContact: string | null;
  executionTermDays: number;
  offerValidityDays: number;
  paymentTerms: string | null;
  exclusions: string | null;
  technicalNotes: string | null;
  baseCurrencyCode: string;
  secondaryCurrencyCode: string;
  presetTemplateIds: string[];
}): Promise<ProjectDetail> {
  return apiRequest<ProjectDetail>('/api/projects', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function issueBudgetVersion(
  projectId: string,
  versionId: string,
): Promise<BudgetVersionDetail> {
  return apiRequest<BudgetVersionDetail>(
    `/api/projects/${projectId}/versions/${versionId}/issue`,
    { method: 'POST' },
  );
}

export function freezeBudgetVersion(
  projectId: string,
  versionId: string,
): Promise<BudgetVersionDetail> {
  return apiRequest<BudgetVersionDetail>(
    `/api/projects/${projectId}/versions/${versionId}/freeze`,
    { method: 'POST' },
  );
}

export function createNextBudgetVersion(
  projectId: string,
  sourceVersionId: string,
): Promise<BudgetVersionDetail> {
  return apiRequest<BudgetVersionDetail>(`/api/projects/${projectId}/versions/next`, {
    method: 'POST',
    body: JSON.stringify({ sourceVersionId }),
  });
}

export function createAdditionalBudgetVersion(
  projectId: string,
  payload: { baseVersionId: string; presetTemplateIds: string[] },
): Promise<BudgetVersionDetail> {
  return apiRequest<BudgetVersionDetail>(`/api/projects/${projectId}/versions/additional`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function syncCatalogPrices(
  projectId: string,
  versionId: string,
  dryRun: boolean,
): Promise<CatalogPriceSyncResult> {
  return apiRequest<CatalogPriceSyncResult>(
    `/api/projects/${projectId}/versions/${versionId}/sync-catalog-prices`,
    {
      method: 'POST',
      body: JSON.stringify({ dryRun }),
    },
  );
}
