import { useState, type FormEvent } from 'react';
import { Link, Navigate, useNavigate } from 'react-router-dom';
import { FormField } from '../../components/ui/FormField';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { ApiError } from '../../services/apiClient';
import { useAuth } from './useAuth';
import styles from './LoginPage.module.css';

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

export function LoginPage() {
  const { isAuthenticated, isAdmin, login } = useAuth();
  const navigate = useNavigate();

  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  if (isAuthenticated) {
    return <Navigate to={isAdmin ? '/admin' : '/app'} replace />;
  }

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);

    const trimmedEmail = email.trim();
    if (!trimmedEmail || !EMAIL_PATTERN.test(trimmedEmail)) {
      setErrorMessage('Ingrese un correo electrónico válido.');
      return;
    }

    if (!password) {
      setErrorMessage('Ingrese su contraseña.');
      return;
    }

    setSubmitting(true);
    try {
      const session = await login({ email: trimmedEmail, password });
      navigate(session.user.role === 'Admin' ? '/admin' : '/app', { replace: true });
    } catch (error) {
      if (error instanceof ApiError) {
        setErrorMessage(error.message);
      } else {
        setErrorMessage('No fue posible iniciar sesión. Verifique la conectividad.');
      }
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className={styles.page}>
      <header className={styles.topBar}>
        <span className={styles.brand}>ARCHIPLAN</span>
        <Link to="/" className={styles.backLink}>
          Volver a inicio
        </Link>
      </header>

      <main className={styles.center}>
        <section className={styles.card} aria-label="Inicio de sesión">
          <div className={styles.cardHeader}>
            <div className={styles.headerText}>
              <span className={styles.cardCode}>AUTH-JWT</span>
              <h1 className={styles.cardTitle}>Acceso a la Plataforma</h1>
            </div>
          </div>

          <form className={styles.form} onSubmit={(e) => void handleSubmit(e)} noValidate>
            <FormField label="Correo electrónico" htmlFor="login-email" required>
              <TechnicalInput
                id="login-email"
                type="email"
                autoComplete="username"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                placeholder="usuario@estudio.com"
              />
            </FormField>

            <FormField label="Contraseña" htmlFor="login-password" required>
              <TechnicalInput
                id="login-password"
                type="password"
                autoComplete="current-password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                placeholder="••••••••"
              />
            </FormField>

            {errorMessage ? (
              <div className={styles.errorBox} role="alert">
                {errorMessage}
              </div>
            ) : null}

            <TechnicalButton type="submit" variant="primary" size="lg" fullWidth disabled={submitting}>
              {submitting ? 'Verificando credenciales...' : 'Ingresar'}
            </TechnicalButton>
          </form>
        </section>
      </main>
    </div>
  );
}
