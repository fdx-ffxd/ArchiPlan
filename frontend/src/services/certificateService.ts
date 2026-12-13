import type {
  CertifiableItemAvailability,
  CertificateTriplicatePayload,
  WorkCertificate,
} from '../types/certificates';
import { apiRequest } from './apiClient';

export function fetchCertificates(projectId: string): Promise<WorkCertificate[]> {
  return apiRequest<WorkCertificate[]>(`/api/projects/${projectId}/certificates`, {
    method: 'GET',
  });
}

export function fetchCertifiableItems(
  projectId: string,
  versionId: string,
): Promise<CertifiableItemAvailability[]> {
  return apiRequest<CertifiableItemAvailability[]>(
    `/api/projects/${projectId}/versions/${versionId}/certifiable-items`,
    { method: 'GET' },
  );
}

export function createCertificate(
  projectId: string,
  payload: {
    budgetVersionId: string;
    periodStart: string;
    periodEnd: string;
    issueDate: string;
    exchangeRateId: string | null;
    appliedExchangeRateValue: number | null;
    appliedExchangeRateDate: string | null;
    appliedExchangeRateType: string | null;
    indexType: string | null;
    baseIndexPeriodId: string | null;
    certIndexPeriodId: string | null;
    retentionFundPercent: number;
    advanceDeductionPercent: number;
    applyProportionalIndirects: boolean;
    applyProportionalFees: boolean;
    notes: string | null;
    lines: { projectItemId: string; currentPeriodQuantity: number }[];
  },
): Promise<WorkCertificate> {
  return apiRequest<WorkCertificate>(`/api/projects/${projectId}/certificates`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function issueCertificate(projectId: string, certId: string): Promise<WorkCertificate> {
  return apiRequest<WorkCertificate>(`/api/projects/${projectId}/certificates/${certId}/issue`, {
    method: 'POST',
  });
}

export function voidCertificate(
  projectId: string,
  certId: string,
  reason: string | null,
): Promise<WorkCertificate> {
  return apiRequest<WorkCertificate>(`/api/projects/${projectId}/certificates/${certId}/void`, {
    method: 'POST',
    body: JSON.stringify({ reason }),
  });
}

export function fetchTriplicatePayload(
  projectId: string,
  certId: string,
): Promise<CertificateTriplicatePayload> {
  return apiRequest<CertificateTriplicatePayload>(
    `/api/projects/${projectId}/certificates/${certId}/triplicate-payload`,
    { method: 'GET' },
  );
}
