import type { ReactNode } from 'react';
import styles from './WorkspaceSheet.module.css';

interface WorkspaceSheetProps {
  title: string;
  meta?: string;
  layout?: 'single' | 'two';
  children: ReactNode;
}

export function WorkspaceSheet({
  title,
  meta,
  layout = 'single',
  children,
}: WorkspaceSheetProps) {
  return (
    <main className={styles.sheet}>
      <div className={styles.inner}>
        <div className={styles.sheetHeader}>
          <h1 className={styles.sheetTitle}>{title}</h1>
          {meta ? <span className={styles.sheetMeta}>{meta}</span> : null}
        </div>
        <div className={layout === 'two' ? styles.gridTwo : styles.gridSingle}>
          {children}
        </div>
      </div>
    </main>
  );
}
