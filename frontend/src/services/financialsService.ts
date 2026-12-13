import type {
  ClientBudgetSummary,
  ContributionCalculationMode,
  FeeCalculationBase,
  FeeCalculationMode,
  IndirectCostCalculationMode,
  IndirectCostCategory,
  ProfessionalBudgetSummary,
} from '../types/financials';
import { apiRequest } from './apiClient';

export function fetchProfessionalSummary(
  projectId: string,
  versionId: string,
  displayCurrency?: string,
): Promise<ProfessionalBudgetSummary> {
  const query = displayCurrency
    ? `?displayCurrency=${encodeURIComponent(displayCurrency)}`
    : '';
  return apiRequest<ProfessionalBudgetSummary>(
    `/api/projects/${projectId}/versions/${versionId}/professional-summary${query}`,
    { method: 'GET' },
  );
}

export function fetchClientBudgetView(
  projectId: string,
  versionId: string,
  displayCurrency?: string,
): Promise<ClientBudgetSummary> {
  const query = displayCurrency
    ? `?displayCurrency=${encodeURIComponent(displayCurrency)}`
    : '';
  return apiRequest<ClientBudgetSummary>(
    `/api/projects/${projectId}/versions/${versionId}/client-view${query}`,
    { method: 'GET' },
  );
}

export function createIndirectCostItem(
  projectId: string,
  versionId: string,
  payload: {
    code: string | null;
    category: IndirectCostCategory;
    description: string;
    calculationMode: IndirectCostCalculationMode;
    value: number;
    applicationOrder: number;
  },
): Promise<ProfessionalBudgetSummary> {
  return apiRequest<ProfessionalBudgetSummary>(
    `/api/projects/${projectId}/versions/${versionId}/indirect-costs`,
    { method: 'POST', body: JSON.stringify(payload) },
  );
}

export function updateIndirectCostItem(
  projectId: string,
  versionId: string,
  itemId: string,
  payload: {
    category: IndirectCostCategory;
    description: string;
    calculationMode: IndirectCostCalculationMode;
    value: number;
    applicationOrder: number;
  },
): Promise<ProfessionalBudgetSummary> {
  return apiRequest<ProfessionalBudgetSummary>(
    `/api/projects/${projectId}/versions/${versionId}/indirect-costs/${itemId}`,
    { method: 'PUT', body: JSON.stringify(payload) },
  );
}

export function deleteIndirectCostItem(
  projectId: string,
  versionId: string,
  itemId: string,
): Promise<ProfessionalBudgetSummary> {
  return apiRequest<ProfessionalBudgetSummary>(
    `/api/projects/${projectId}/versions/${versionId}/indirect-costs/${itemId}`,
    { method: 'DELETE' },
  );
}

export function updateProfessionalFeeConfig(
  projectId: string,
  versionId: string,
  payload: {
    feeMode: FeeCalculationMode;
    feeBase: FeeCalculationBase;
    feeValue: number;
    pensionContributionMode: ContributionCalculationMode;
    pensionContributionValue: number;
    collegeContributionMode: ContributionCalculationMode;
    collegeContributionValue: number;
    clientGlobalIndirectLabel: string;
    showFeesAndContributionsInClientView: boolean;
  },
): Promise<ProfessionalBudgetSummary> {
  return apiRequest<ProfessionalBudgetSummary>(
    `/api/projects/${projectId}/versions/${versionId}/professional-fees`,
    { method: 'PUT', body: JSON.stringify(payload) },
  );
}
