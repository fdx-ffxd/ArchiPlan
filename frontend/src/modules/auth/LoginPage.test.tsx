import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRoutes } from '../../App';
import { AuthProvider } from './AuthContext';

describe('LoginPage', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('valida el formato de correo y la obligatoriedad de contraseña en español', async () => {
    render(
      <MemoryRouter initialEntries={['/login']}>
        <AuthProvider>
          <AppRoutes />
        </AuthProvider>
      </MemoryRouter>,
    );

    fireEvent.click(screen.getByRole('button', { name: 'Ingresar' }));
    expect(screen.getByRole('alert')).toHaveTextContent('Ingrese un correo electrónico válido.');

    fireEvent.change(screen.getByLabelText('Correo electrónico'), {
      target: { value: 'arquitecto@archiplan.local' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Ingresar' }));
    expect(screen.getByRole('alert')).toHaveTextContent('Ingrese su contraseña.');
  });

  it('muestra error devuelto por la API ante credenciales inválidas', async () => {
    vi.spyOn(globalThis, 'fetch').mockResolvedValue({
      ok: false,
      status: 401,
      json: async () => ({ error: 'Credenciales inválidas.' }),
    } as Response);

    render(
      <MemoryRouter initialEntries={['/login']}>
        <AuthProvider>
          <AppRoutes />
        </AuthProvider>
      </MemoryRouter>,
    );

    fireEvent.change(screen.getByLabelText('Correo electrónico'), {
      target: { value: 'arquitecto@archiplan.local' },
    });
    fireEvent.change(screen.getByLabelText('Contraseña'), {
      target: { value: 'Incorrecta123!' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Ingresar' }));

    await waitFor(() => {
      expect(screen.getByRole('alert')).toHaveTextContent('Credenciales inválidas.');
    });
  });

  it('redirige al espacio profesional (/app) al autenticarse como Professional', async () => {
    const expiresAt = new Date(Date.now() + 15 * 60_000).toISOString();
    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url === '/api/auth/login') {
        return {
          ok: true,
          status: 200,
          json: async () => ({
            accessToken: 'jwt-prof-token',
            accessTokenExpiresAtUtc: expiresAt,
            refreshToken: 'refresh-prof-token',
            refreshTokenExpiresAtUtc: expiresAt,
            user: {
              id: 'u-prof',
              email: 'arquitecto@archiplan.local',
              fullName: 'Arquitecto Titular',
              role: 'Professional',
              tenantId: 't-1',
              tenantCode: 'EST-001',
              tenantName: 'Estudio Base',
            },
          }),
        } as Response;
      }

      if (url === '/api/projects') {
        return {
          ok: true,
          status: 200,
          json: async () => [],
        } as Response;
      }

      return {
        ok: true,
        status: 200,
        json: async () => ({
          id: 'u-prof',
          email: 'arquitecto@archiplan.local',
          fullName: 'Arquitecto Titular',
          role: 'Professional',
          tenantId: 't-1',
          tenantCode: 'EST-001',
          tenantName: 'Estudio Base',
        }),
      } as Response;
    });

    render(
      <MemoryRouter initialEntries={['/login']}>
        <AuthProvider>
          <AppRoutes />
        </AuthProvider>
      </MemoryRouter>,
    );

    fireEvent.change(screen.getByLabelText('Correo electrónico'), {
      target: { value: 'arquitecto@archiplan.local' },
    });
    fireEvent.change(screen.getByLabelText('Contraseña'), {
      target: { value: 'Arqui1234!' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Ingresar' }));

    await waitFor(() => {
      expect(screen.getByText(/Cartera de Proyectos de Arquitectura/i)).toBeInTheDocument();
    });
  });
});
