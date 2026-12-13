import type {
  ActualExecutionExpense,
  ExecutionExpenseCategory,
  ProjectVarianceReport,
} from '../types/execution';
import { apiRequest } from './apiClient';

export function fetchActualExpenses(
  projectId: string,
  params?: { versionId?: string; itemId?: string },
): Promise<ActualExecutionExpense[]> {
  const query = new URLSearchParams();
  if (params?.versionId) {
    query.set('versionId', params.versionId);
  }
  if (params?.itemId) {
    query.set('itemId', params.itemId);
  }
  const suffix = query.toString() ? `?${query.toString()}` : '';
  return apiRequest<ActualExecutionExpense[]>(`/api/projects/${projectId}/actual-expenses${suffix}`, {
    method: 'GET',
  });
}

export function createActualExpense(
  projectId: string,
  payload: {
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
    appliedExchangeRate: number | null;
    category: ExecutionExpenseCategory;
    notes: string | null;
  },
): Promise<ActualExecutionExpense> {
  return apiRequest<ActualExecutionExpense>(`/api/projects/${projectId}/actual-expenses`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function deleteActualExpense(projectId: string, expenseId: string): Promise<void> {
  return apiRequest<void>(`/api/projects/${projectId}/actual-expenses/${expenseId}`, {
    method: 'DELETE',
  });
}

export function fetchVarianceReport(
  projectId: string,
  versionId: string,
): Promise<ProjectVarianceReport> {
  return apiRequest<ProjectVarianceReport>(
    `/api/projects/${projectId}/versions/${versionId}/variance-report`,
    { method: 'GET' },
  );
}
