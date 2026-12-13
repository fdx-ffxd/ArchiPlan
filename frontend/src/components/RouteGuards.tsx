import type { ReactNode } from 'react';
import { Link, Navigate } from 'react-router-dom';
import { useAuth } from '../modules/auth/useAuth';
import styles from './RouteGuards.module.css';

interface GuardProps {
  children: ReactNode;
}

export function ProtectedRoute({ children }: GuardProps) {
  const { isAuthenticated } = useAuth();

  if (!isAuthenticated) {
    return <Navigate to="/login" replace />;
  }

  return <>{children}</>;
}

export function AdminRoute({ children }: GuardProps) {
  const { isAuthenticated, isAdmin } = useAuth();

  if (!isAuthenticated) {
    return <Navigate to="/login" replace />;
  }

  if (!isAdmin) {
    return (
      <main className={styles.container}>
        <section className={styles.card} role="alert">
          <div className={styles.header}>HTTP 403 · ACCESO RESTRINGIDO</div>
          <div className={styles.body}>
            <h1 className={styles.title}>Permisos insuficientes</h1>
            <p className={styles.text}>
              El Panel de Administración requiere rol de Administrador de la plataforma.
            </p>
            <Link to="/app" className={styles.backLink}>
              Volver al espacio de trabajo
            </Link>
          </div>
        </section>
      </main>
    );
  }

  return <>{children}</>;
}
