import type {
  AdminUserItem,
  AuditLogItem,
  AuditLogQuery,
  CreateTenantPayload,
  CreateUserPayload,
  TenantItem,
  UpdateTenantPayload,
  UpdateUserPayload,
} from '../types/admin';
import { apiRequest } from './apiClient';

export function fetchTenants(): Promise<TenantItem[]> {
  return apiRequest<TenantItem[]>('/api/admin/tenants', { method: 'GET' });
}

export function createTenant(payload: CreateTenantPayload): Promise<TenantItem> {
  return apiRequest<TenantItem>('/api/admin/tenants', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function updateTenant(id: string, payload: UpdateTenantPayload): Promise<TenantItem> {
  return apiRequest<TenantItem>(`/api/admin/tenants/${id}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function setTenantStatus(id: string, isActive: boolean): Promise<TenantItem> {
  return apiRequest<TenantItem>(`/api/admin/tenants/${id}/status`, {
    method: 'PATCH',
    body: JSON.stringify({ isActive }),
  });
}

export function fetchUsers(): Promise<AdminUserItem[]> {
  return apiRequest<AdminUserItem[]>('/api/admin/users', { method: 'GET' });
}

export function createUser(payload: CreateUserPayload): Promise<AdminUserItem> {
  return apiRequest<AdminUserItem>('/api/admin/users', {
    method: 'POST',
    body: JSON.stringify(payload),
  });
}

export function updateUser(id: string, payload: UpdateUserPayload): Promise<AdminUserItem> {
  return apiRequest<AdminUserItem>(`/api/admin/users/${id}`, {
    method: 'PUT',
    body: JSON.stringify(payload),
  });
}

export function setUserStatus(id: string, isActive: boolean): Promise<AdminUserItem> {
  return apiRequest<AdminUserItem>(`/api/admin/users/${id}/status`, {
    method: 'PATCH',
    body: JSON.stringify({ isActive }),
  });
}

export function fetchAuditLogs(query: AuditLogQuery): Promise<AuditLogItem[]> {
  const params = new URLSearchParams();
  if (query.fromUtc) {
    params.set('fromUtc', query.fromUtc);
  }
  if (query.toUtc) {
    params.set('toUtc', query.toUtc);
  }
  if (query.userEmail) {
    params.set('userEmail', query.userEmail);
  }
  if (query.limit) {
    params.set('limit', String(query.limit));
  }

  const suffix = params.toString() ? `?${params.toString()}` : '';
  return apiRequest<AuditLogItem[]>(`/api/admin/audit-logs${suffix}`, { method: 'GET' });
}
