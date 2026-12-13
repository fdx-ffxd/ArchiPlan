import type { UserRole } from './auth';

export interface TenantItem {
  id: string;
  code: string;
  name: string;
  taxId: string | null;
  isActive: boolean;
  createdAtUtc: string;
  updatedAtUtc: string | null;
}

export interface CreateTenantPayload {
  code: string;
  name: string;
  taxId: string | null;
}

export interface UpdateTenantPayload {
  name: string;
  taxId: string | null;
  isActive: boolean;
}

export interface AdminUserItem {
  id: string;
  email: string;
  fullName: string;
  role: UserRole;
  tenantId: string | null;
  tenantCode: string | null;
  tenantName: string | null;
  isActive: boolean;
  createdAtUtc: string;
  updatedAtUtc: string | null;
}

export interface CreateUserPayload {
  email: string;
  fullName: string;
  password: string;
  role: UserRole;
  tenantId: string | null;
}

export interface UpdateUserPayload {
  fullName: string;
  role: UserRole;
  tenantId: string | null;
  isActive: boolean;
  newPassword: string | null;
}

export interface AuditLogItem {
  id: string;
  tenantId: string | null;
  userId: string | null;
  userEmail: string | null;
  action: string;
  entityType: string;
  entityId: string | null;
  details: string | null;
  occurredAtUtc: string;
}

export interface AuditLogQuery {
  fromUtc?: string;
  toUtc?: string;
  userEmail?: string;
  limit?: number;
}
