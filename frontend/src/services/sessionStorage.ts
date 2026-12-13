import type { AuthTokenResponse } from '../types/auth';

const STORAGE_KEY = 'archiplan.session';

type SessionListener = (session: AuthTokenResponse | null) => void;

const listeners = new Set<SessionListener>();

export function loadStoredSession(): AuthTokenResponse | null {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    if (!raw) {
      return null;
    }
    const parsed = JSON.parse(raw) as AuthTokenResponse;
    if (!parsed.accessToken || !parsed.refreshToken || !parsed.user) {
      return null;
    }
    return parsed;
  } catch {
    return null;
  }
}

export function saveStoredSession(session: AuthTokenResponse): void {
  window.localStorage.setItem(STORAGE_KEY, JSON.stringify(session));
  listeners.forEach((listener) => listener(session));
}

export function clearStoredSession(): void {
  window.localStorage.removeItem(STORAGE_KEY);
  listeners.forEach((listener) => listener(null));
}

export function subscribeSessionChanges(listener: SessionListener): () => void {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}
