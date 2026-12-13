import type { AuthTokenResponse } from '../types/auth';
import {
  clearStoredSession,
  loadStoredSession,
  saveStoredSession,
} from './sessionStorage';

export class ApiError extends Error {
  public readonly status: number;

  public constructor(status: number, message: string) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
  }
}

interface ErrorPayload {
  error?: string;
  title?: string;
  detail?: string;
}

let inflightRefresh: Promise<AuthTokenResponse | null> | null = null;

async function extractErrorMessage(response: Response): Promise<string> {
  try {
    const body = (await response.json()) as ErrorPayload;
    if (body.error) {
      return body.error;
    }
    if (body.detail) {
      return body.detail;
    }
    if (body.title) {
      return body.title;
    }
  } catch {
    // Ignore non-JSON bodies
  }

  return `Error HTTP ${response.status} al comunicarse con el servidor.`;
}

export async function performSilentRefresh(): Promise<AuthTokenResponse | null> {
  if (inflightRefresh) {
    return inflightRefresh;
  }

  const current = loadStoredSession();
  if (!current?.refreshToken) {
    clearStoredSession();
    return null;
  }

  inflightRefresh = (async () => {
    try {
      const response = await fetch('/api/auth/refresh', {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Accept: 'application/json',
        },
        body: JSON.stringify({ refreshToken: current.refreshToken }),
      });

      if (!response.ok) {
        clearStoredSession();
        return null;
      }

      const refreshed = (await response.json()) as AuthTokenResponse;
      saveStoredSession(refreshed);
      return refreshed;
    } catch {
      return null;
    } finally {
      inflightRefresh = null;
    }
  })();

  return inflightRefresh;
}

function isTokenExpiringSoon(expiresAtUtc: string): boolean {
  const expiresAtMs = Date.parse(expiresAtUtc);
  if (Number.isNaN(expiresAtMs)) {
    return false;
  }
  return expiresAtMs - Date.now() <= 60_000;
}

export async function apiRequest<T>(
  url: string,
  options: RequestInit = {},
  requiresAuth = true,
): Promise<T> {
  let session = requiresAuth ? loadStoredSession() : null;

  if (requiresAuth && session && isTokenExpiringSoon(session.accessTokenExpiresAtUtc)) {
    const refreshed = await performSilentRefresh();
    if (refreshed) {
      session = refreshed;
    }
  }

  const execute = (token?: string) => {
    const headers = new Headers(options.headers);
    headers.set('Accept', 'application/json');
    if (options.body && !headers.has('Content-Type')) {
      headers.set('Content-Type', 'application/json');
    }
    if (token) {
      headers.set('Authorization', `Bearer ${token}`);
    }
    return fetch(url, { ...options, headers });
  };

  let response = await execute(session?.accessToken);

  if (requiresAuth && response.status === 401 && session?.refreshToken) {
    const refreshed = await performSilentRefresh();
    if (refreshed) {
      response = await execute(refreshed.accessToken);
    }
  }

  if (!response.ok) {
    throw new ApiError(response.status, await extractErrorMessage(response));
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}
