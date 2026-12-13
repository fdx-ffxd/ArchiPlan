import type {
  ApplySupplierQuoteResult,
  ResourceExplosion,
  ResourceQuoteComparison,
  Supplier,
  SupplierQuote,
} from '../types/procurement';
import { apiRequest } from './apiClient';

export function fetchResourceExplosion(
  projectId: string,
  versionId: string,
  resourceType?: 'ALL' | 'MAT' | 'MO' | 'EQ' | 'SC',
): Promise<ResourceExplosion> {
  const query =
    resourceType && resourceType !== 'ALL'
      ? `?resourceType=${encodeURIComponent(resourceType)}`
      : '';
  return apiRequest<ResourceExplosion>(
    `/api/projects/${projectId}/versions/${versionId}/resource-explosion${query}`,
    { method: 'GET' },
  );
}

export function fetchSuppliers(search?: string): Promise<Supplier[]> {
  const query = search?.trim() ? `?search=${encodeURIComponent(search.trim())}` : '';
  return apiRequest<Supplier[]>(`/api/suppliers${query}`, { method: 'GET' });
}

export function createSupplier(payload: {
  legalName: string;
  taxId: string | null;
  specialty: string;
  contactName: string | null;
  email: string | null;
  phone: string | null;
  notes: string | null;
}): Promise<Supplier> {
  return apiRequest<Supplier>('/api/suppliers', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function updateSupplier(
  supplierId: string,
  payload: {
    legalName: string;
    taxId: string | null;
    specialty: string;
    contactName: string | null;
    email: string | null;
    phone: string | null;
    notes: string | null;
  },
): Promise<Supplier> {
  return apiRequest<Supplier>(`/api/suppliers/${supplierId}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function deleteSupplier(supplierId: string): Promise<void> {
  return apiRequest<void>(`/api/suppliers/${supplierId}`, { method: 'DELETE' });
}

export function createSupplierQuote(
  supplierId: string,
  payload: {
    resourceCode: string;
    resourceName: string;
    unit: string;
    currencyCode: string;
    unitPrice: number;
    quoteDate: string;
    validUntilDate: string | null;
    paymentTerms: string | null;
    notes: string | null;
  },
): Promise<SupplierQuote> {
  return apiRequest<SupplierQuote>(`/api/suppliers/${supplierId}/quotes`, {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function deleteSupplierQuote(supplierId: string, quoteId: string): Promise<void> {
  return apiRequest<void>(`/api/suppliers/${supplierId}/quotes/${quoteId}`, {
    method: 'DELETE',
  });
}

export function fetchQuoteComparisons(resourceCode?: string): Promise<ResourceQuoteComparison[]> {
  const query = resourceCode?.trim()
    ? `?resourceCode=${encodeURIComponent(resourceCode.trim())}`
    : '';
  return apiRequest<ResourceQuoteComparison[]>(`/api/suppliers/comparisons${query}`, {
    method: 'GET',
  });
}

export function applySupplierQuoteToVersion(
  projectId: string,
  versionId: string,
  supplierQuoteId: string,
): Promise<ApplySupplierQuoteResult> {
  return apiRequest<ApplySupplierQuoteResult>(
    `/api/projects/${projectId}/versions/${versionId}/apply-supplier-quote`,
    {
      method: 'POST',
      body: JSON.stringify({ supplierQuoteId }),
    },
  );
}
