import styles from './StatusBadge.module.css';

type StatusBadgeVariant = 'solid' | 'subtle' | 'outline' | 'dashed';

interface StatusBadgeProps {
  label: string;
  variant?: StatusBadgeVariant;
}

export function StatusBadge({ label, variant = 'outline' }: StatusBadgeProps) {
  return <span className={`${styles.badge} ${styles[variant]}`}>{label}</span>;
}
