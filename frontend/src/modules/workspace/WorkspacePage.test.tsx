import { render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRoutes } from '../../App';
import { saveStoredSession } from '../../services/sessionStorage';
import type { UserRole } from '../../types/auth';
import { AuthProvider } from '../auth/AuthContext';

function seedSession(role: UserRole) {
  const expiresAt = new Date(Date.now() + 15 * 60_000).toISOString();
  saveStoredSession({
    accessToken: `jwt-${role}`,
    accessTokenExpiresAtUtc: expiresAt,
    refreshToken: `refresh-${role}`,
    refreshTokenExpiresAtUtc: expiresAt,
    user: {
      id: `u-${role}`,
      email: role === 'Admin' ? 'admin@archiplan.local' : 'arquitecto@archiplan.local',
      fullName: role === 'Admin' ? 'Administrador Plataforma' : 'Arquitecto Titular',
      role,
      tenantId: role === 'Admin' ? null : 't-1',
      tenantCode: role === 'Admin' ? null : 'EST-001',
      tenantName: role === 'Admin' ? null : 'Estudio Base',
    },
  });

  vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
    const url = typeof input === 'string' ? input : input.toString();
    if (url === '/api/projects') {
      return { ok: true, status: 200, json: async () => [] } as Response;
    }

    return {
      ok: true,
      status: 200,
      json: async () => ({
        id: `u-${role}`,
        email: role === 'Admin' ? 'admin@archiplan.local' : 'arquitecto@archiplan.local',
        fullName: role === 'Admin' ? 'Administrador Plataforma' : 'Arquitecto Titular',
        role,
        tenantId: role === 'Admin' ? null : 't-1',
        tenantCode: role === 'Admin' ? null : 'EST-001',
        tenantName: role === 'Admin' ? null : 'Estudio Base',
      }),
    } as Response;
  });
}

describe('WorkspacePage Shell', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('oculta botón ADMIN para Professional y carga la cartera de proyectos en /app', async () => {
    seedSession('Professional');

    render(
      <MemoryRouter
        initialEntries={['/app']}
        future={{ v7_startTransition: true, v7_relativeSplatPath: true }}
      >
        <AuthProvider>
          <AppRoutes />
        </AuthProvider>
      </MemoryRouter>,
    );

    await waitFor(() => {
      expect(screen.getByText(/Cartera de Proyectos de Arquitectura/i)).toBeInTheDocument();
    });

    expect(screen.queryByRole('button', { name: 'ADMIN' })).not.toBeInTheDocument();
  });

  it('muestra botón ADMIN en el Ribbon para usuarios con rol Admin', async () => {
    seedSession('Admin');

    render(
      <MemoryRouter
        initialEntries={['/app']}
        future={{ v7_startTransition: true, v7_relativeSplatPath: true }}
      >
        <AuthProvider>
          <AppRoutes />
        </AuthProvider>
      </MemoryRouter>,
    );

    await waitFor(() => {
      expect(screen.getByRole('button', { name: 'ADMIN' })).toBeInTheDocument();
    });
  });
});
