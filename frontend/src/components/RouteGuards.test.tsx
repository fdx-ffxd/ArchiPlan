import { render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRoutes } from '../App';
import { AuthProvider } from '../modules/auth/AuthContext';
import { saveStoredSession } from '../services/sessionStorage';

describe('RouteGuards', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('redirige a /login cuando un usuario anónimo intenta ingresar a /app o /admin', () => {
    render(
      <MemoryRouter initialEntries={['/app']}>
        <AuthProvider>
          <AppRoutes />
        </AuthProvider>
      </MemoryRouter>,
    );

    expect(screen.getByRole('heading', { name: 'Acceso a la Plataforma' })).toBeInTheDocument();
  });

  it('bloquea con 403 cuando un Professional intenta acceder a /admin', async () => {
    const expiresAt = new Date(Date.now() + 15 * 60_000).toISOString();
    saveStoredSession({
      accessToken: 'jwt-prof',
      accessTokenExpiresAtUtc: expiresAt,
      refreshToken: 'refresh-prof',
      refreshTokenExpiresAtUtc: expiresAt,
      user: {
        id: 'u-1',
        email: 'arquitecto@archiplan.local',
        fullName: 'Arquitecto Titular',
        role: 'Professional',
        tenantId: 't-1',
        tenantCode: 'EST-001',
        tenantName: 'Estudio Base',
      },
    });

    vi.spyOn(globalThis, 'fetch').mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => ({
        id: 'u-1',
        email: 'arquitecto@archiplan.local',
        fullName: 'Arquitecto Titular',
        role: 'Professional',
        tenantId: 't-1',
        tenantCode: 'EST-001',
        tenantName: 'Estudio Base',
      }),
    } as Response);

    render(
      <MemoryRouter
        initialEntries={['/admin']}
        future={{ v7_startTransition: true, v7_relativeSplatPath: true }}
      >
        <AuthProvider>
          <AppRoutes />
        </AuthProvider>
      </MemoryRouter>,
    );

    await waitFor(() => {
      expect(screen.getByRole('alert')).toHaveTextContent('HTTP 403 · ACCESO RESTRINGIDO');
    });
    expect(screen.getByRole('link', { name: 'Volver al espacio de trabajo' })).toBeInTheDocument();
  });

  it('permite acceder al Panel de Administración cuando la sesión tiene rol Admin', async () => {
    const expiresAt = new Date(Date.now() + 15 * 60_000).toISOString();
    saveStoredSession({
      accessToken: 'jwt-admin',
      accessTokenExpiresAtUtc: expiresAt,
      refreshToken: 'refresh-admin',
      refreshTokenExpiresAtUtc: expiresAt,
      user: {
        id: 'u-admin',
        email: 'admin@archiplan.local',
        fullName: 'Administrador Plataforma',
        role: 'Admin',
        tenantId: null,
        tenantCode: null,
        tenantName: null,
      },
    });

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url === '/api/auth/me') {
        return {
          ok: true,
          status: 200,
          json: async () => ({
            id: 'u-admin',
            email: 'admin@archiplan.local',
            fullName: 'Administrador Plataforma',
            role: 'Admin',
            tenantId: null,
            tenantCode: null,
            tenantName: null,
          }),
        } as Response;
      }

      if (url === '/api/admin/tenants') {
        return {
          ok: true,
          status: 200,
          json: async () => [
            {
              id: 't-1',
              code: 'EST-001',
              name: 'Estudio Base de Arquitectura',
              taxId: '30-00000000-0',
              isActive: true,
              createdAtUtc: '2026-12-12T10:00:00Z',
              updatedAtUtc: null,
            },
          ],
        } as Response;
      }

      return {
        ok: true,
        status: 200,
        json: async () => [],
      } as Response;
    });

    render(
      <MemoryRouter initialEntries={['/admin']}>
        <AuthProvider>
          <AppRoutes />
        </AuthProvider>
      </MemoryRouter>,
    );

    await waitFor(() => {
      expect(screen.getByText('Estudios de Arquitectura (Tenants)')).toBeInTheDocument();
      expect(screen.getByText('Estudio Base de Arquitectura')).toBeInTheDocument();
    });
  });
});
