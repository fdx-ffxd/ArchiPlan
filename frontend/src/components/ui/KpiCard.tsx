import type { ReactNode } from 'react';
import styles from './KpiCard.module.css';

interface KpiCardProps {
  label: string;
  value: ReactNode;
  secondary?: ReactNode;
  badge?: ReactNode;
  emphasis?: boolean;
}

export function KpiCard({ label, value, secondary, badge, emphasis = false }: KpiCardProps) {
  return (
    <div className={`${styles.card} ${emphasis ? styles.emphasis : ''}`}>
      <div className={styles.topRow}>
        <span className={styles.label}>{label}</span>
        {badge ? <div className={styles.badge}>{badge}</div> : null}
      </div>
      <div className={styles.value}>{value}</div>
      {secondary ? <div className={styles.secondary}>{secondary}</div> : null}
    </div>
  );
}
