import type { AuthTokenResponse, AuthUser, LoginPayload } from '../types/auth';
import { apiRequest } from './apiClient';

export function loginWithCredentials(payload: LoginPayload): Promise<AuthTokenResponse> {
  return apiRequest<AuthTokenResponse>(
    '/api/auth/login',
    {
      method: 'POST',
      body: JSON.stringify(payload),
    },
    false,
  );
}

export function logoutWithRefreshToken(refreshToken: string): Promise<void> {
  return apiRequest<void>(
    '/api/auth/logout',
    {
      method: 'POST',
      body: JSON.stringify({ refreshToken }),
    },
    false,
  );
}

export function fetchCurrentUser(): Promise<AuthUser> {
  return apiRequest<AuthUser>('/api/auth/me', { method: 'GET' }, true);
}
