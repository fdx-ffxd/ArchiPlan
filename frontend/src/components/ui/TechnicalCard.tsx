import type { ReactNode } from 'react';
import styles from './TechnicalCard.module.css';

interface TechnicalCardProps {
  code?: string;
  title: string;
  headerRight?: ReactNode;
  headerLayout?: 'inline' | 'stacked';
  actions?: ReactNode;
  children: ReactNode;
}

export function TechnicalCard({
  code,
  title,
  headerRight,
  headerLayout = 'inline',
  actions,
  children,
}: TechnicalCardProps) {
  return (
    <article className={styles.card}>
      <div className={`${styles.header} ${headerLayout === 'stacked' ? styles.headerStacked : ''}`}>
        <div className={styles.headingGroup}>
          {code ? <span className={styles.code}>{code}</span> : null}
          <h2 className={styles.title}>{title}</h2>
        </div>
        {headerRight ? <div className={styles.headerRight}>{headerRight}</div> : null}
      </div>
      <div className={styles.body}>{children}</div>
      {actions ? <div className={styles.footer}>{actions}</div> : null}
    </article>
  );
}
