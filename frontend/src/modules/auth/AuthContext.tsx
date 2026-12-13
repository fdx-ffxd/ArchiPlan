import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react';
import { performSilentRefresh } from '../../services/apiClient';
import {
  fetchCurrentUser,
  loginWithCredentials,
  logoutWithRefreshToken,
} from '../../services/authService';
import {
  clearStoredSession,
  loadStoredSession,
  saveStoredSession,
  subscribeSessionChanges,
} from '../../services/sessionStorage';
import type { AuthTokenResponse, LoginPayload } from '../../types/auth';
import { AuthContext, type AuthContextValue } from './authContextValue';

interface AuthProviderProps {
  children: ReactNode;
}

export function AuthProvider({ children }: AuthProviderProps) {
  const [session, setSession] = useState<AuthTokenResponse | null>(() => loadStoredSession());

  useEffect(() => subscribeSessionChanges(setSession), []);

  useEffect(() => {
    if (!session) {
      return;
    }

    const expiresAtMs = Date.parse(session.accessTokenExpiresAtUtc);
    if (Number.isNaN(expiresAtMs)) {
      return;
    }

    const refreshDelayMs = Math.max(expiresAtMs - Date.now() - 60_000, 1_000);
    const timer = window.setTimeout(() => {
      void performSilentRefresh();
    }, refreshDelayMs);

    return () => window.clearTimeout(timer);
  }, [session]);

  const accessToken = session?.accessToken ?? null;

  useEffect(() => {
    if (!accessToken) {
      return;
    }

    let cancelled = false;
    void fetchCurrentUser()
      .then((freshUser) => {
        if (cancelled) {
          return;
        }
        const current = loadStoredSession();
        if (current && current.user.id === freshUser.id) {
          const updated: AuthTokenResponse = { ...current, user: freshUser };
          saveStoredSession(updated);
        }
      })
      .catch(() => {
        // Keep current session until explicit 401/refresh failure clears it
      });

    return () => {
      cancelled = true;
    };
  }, [accessToken]);

  const login = useCallback(async (payload: LoginPayload): Promise<AuthTokenResponse> => {
    const result = await loginWithCredentials(payload);
    saveStoredSession(result);
    return result;
  }, []);

  const logout = useCallback(async (): Promise<void> => {
    const current = loadStoredSession();
    clearStoredSession();
    if (current?.refreshToken) {
      try {
        await logoutWithRefreshToken(current.refreshToken);
      } catch {
        // Local session already cleared deterministically
      }
    }
  }, []);

  const value = useMemo<AuthContextValue>(
    () => ({
      session,
      user: session?.user ?? null,
      isAuthenticated: Boolean(session?.accessToken && session?.user),
      isAdmin: session?.user.role === 'Admin',
      login,
      logout,
    }),
    [session, login, logout],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
