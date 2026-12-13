import { useEffect, useRef } from 'react';
import styles from './ToastNotification.module.css';

export interface ToastMessage {
  code?: string;
  message: string;
  variant?: 'info' | 'alert';
}

interface ToastNotificationProps {
  toast: ToastMessage | null;
  onDismiss: () => void;
  durationMs?: number;
}

export function ToastNotification({
  toast,
  onDismiss,
  durationMs = 4500,
}: ToastNotificationProps) {
  const onDismissRef = useRef(onDismiss);
  onDismissRef.current = onDismiss;

  useEffect(() => {
    if (!toast || durationMs <= 0) {
      return;
    }

    const timer = window.setTimeout(() => onDismissRef.current(), durationMs);
    return () => window.clearTimeout(timer);
  }, [toast, durationMs]);

  if (!toast) {
    return null;
  }

  const isAlert = toast.variant === 'alert';

  return (
    <div
      className={`${styles.toast} ${isAlert ? styles.alert : ''}`}
      role={isAlert ? 'alert' : 'status'}
    >
      <div className={styles.content}>
        {toast.code ? <span className={styles.code}>{toast.code}</span> : null}
        <p className={styles.message}>{toast.message}</p>
      </div>
      <button
        type="button"
        className={styles.dismissButton}
        aria-label="Cerrar notificación"
        onClick={onDismiss}
      >
        OK
      </button>
    </div>
  );
}
