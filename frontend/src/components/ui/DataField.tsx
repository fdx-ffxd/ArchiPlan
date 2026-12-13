import type { ReactNode } from 'react';
import styles from './DataField.module.css';

interface DataFieldProps {
  label: string;
  htmlFor?: string;
  required?: boolean;
  hint?: string;
  error?: string | null;
  value?: string;
  mono?: boolean;
  children?: ReactNode;
}

export function DataField({
  label,
  htmlFor,
  required = false,
  hint,
  error,
  value,
  mono = false,
  children,
}: DataFieldProps) {
  if (children !== undefined) {
    return (
      <div className={styles.field}>
        <label htmlFor={htmlFor} className={styles.label}>
          {label}
          {required ? <span className={styles.requiredMark}>*</span> : null}
        </label>
        {children}
        {hint ? <span className={styles.hint}>{hint}</span> : null}
        {error ? (
          <span className={styles.error} role="alert">
            {error}
          </span>
        ) : null}
      </div>
    );
  }

  return (
    <div className={styles.readonlyBox}>
      <span className={styles.label}>{label}</span>
      <span
        className={`${styles.readonlyValue} ${mono ? styles.monoValue : ''}`}
        data-numeric={mono ? 'true' : undefined}
      >
        {value ?? '—'}
      </span>
    </div>
  );
}
