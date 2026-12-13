import { createContext } from 'react';
import type { AuthTokenResponse, AuthUser, LoginPayload } from '../../types/auth';

export interface AuthContextValue {
  session: AuthTokenResponse | null;
  user: AuthUser | null;
  isAuthenticated: boolean;
  isAdmin: boolean;
  login: (payload: LoginPayload) => Promise<AuthTokenResponse>;
  logout: () => Promise<void>;
}

export const AuthContext = createContext<AuthContextValue | null>(null);
