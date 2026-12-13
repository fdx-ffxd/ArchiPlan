import type { ReactNode } from 'react';
import styles from './ProjectContextBar.module.css';

interface ProjectContextBarProps {
  ariaLabel?: string;
  left: ReactNode;
  right?: ReactNode;
}

export function ProjectContextBar({
  ariaLabel = 'Contexto de proyecto y versión',
  left,
  right,
}: ProjectContextBarProps) {
  return (
    <div className={styles.bar} role="region" aria-label={ariaLabel}>
      <div className={styles.leftZone}>{left}</div>
      {right ? <div className={styles.rightZone}>{right}</div> : null}
    </div>
  );
}
