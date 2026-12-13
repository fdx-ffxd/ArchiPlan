import { TechnicalButton } from './TechnicalButton';
import { TechnicalModal } from './TechnicalModal';
import styles from './ConfirmDialog.module.css';

interface ConfirmDialogProps {
  title: string;
  message: string;
  confirmLabel?: string;
  cancelLabel?: string;
  busy?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}

export function ConfirmDialog({
  title,
  message,
  confirmLabel = 'Confirmar',
  cancelLabel = 'Cancelar',
  busy = false,
  onConfirm,
  onCancel,
}: ConfirmDialogProps) {
  return (
    <TechnicalModal
      title={title}
      code="CONF"
      onClose={onCancel}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onCancel} disabled={busy}>
            {cancelLabel}
          </TechnicalButton>
          <TechnicalButton variant="primary" disabled={busy} onClick={onConfirm}>
            {busy ? 'Procesando...' : confirmLabel}
          </TechnicalButton>
        </>
      }
    >
      <p className={styles.message}>{message}</p>
    </TechnicalModal>
  );
}
