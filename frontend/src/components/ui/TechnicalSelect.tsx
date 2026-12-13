import type { ReactNode, SelectHTMLAttributes } from 'react';
import styles from './TechnicalControls.module.css';

interface TechnicalSelectProps extends SelectHTMLAttributes<HTMLSelectElement> {
  mono?: boolean;
  children: ReactNode;
}

export function TechnicalSelect({
  mono = false,
  className,
  children,
  ...rest
}: TechnicalSelectProps) {
  const selectClasses = [styles.select, mono ? styles.mono : null, className]
    .filter(Boolean)
    .join(' ');

  return (
    <span className={styles.selectWrapper}>
      <select className={selectClasses} {...rest}>
        {children}
      </select>
      <span className={styles.selectCaret} aria-hidden="true">
        <svg
          width="10"
          height="6"
          viewBox="0 0 10 6"
          fill="none"
          stroke="currentColor"
          strokeWidth="1.5"
          strokeLinecap="square"
          strokeLinejoin="miter"
        >
          <polyline points="1,1 5,5 9,1" />
        </svg>
      </span>
    </span>
  );
}
