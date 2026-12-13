import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it } from 'vitest';
import { AppRoutes } from '../../App';
import { AuthProvider } from '../auth/AuthContext';

describe('LandingPage', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  it('renderiza la presentación técnica de los 6 módulos y el acceso a Login', () => {
    render(
      <MemoryRouter initialEntries={['/']}>
        <AuthProvider>
          <AppRoutes />
        </AuthProvider>
      </MemoryRouter>,
    );

    expect(
      screen.getByRole('heading', {
        name: /Presupuestos, Control Económico y Certificación de Obras de Arquitectura/i,
      }),
    ).toBeInTheDocument();
    expect(screen.getByText('MOD-01')).toBeInTheDocument();
    expect(screen.getByText('MOD-06')).toBeInTheDocument();
    expect(screen.getAllByRole('link', { name: 'Iniciar sesión' }).length).toBeGreaterThanOrEqual(1);
  });
});
