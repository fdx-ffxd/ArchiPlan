import { useState, type FormEvent } from 'react';
import { FormField } from '../../components/ui/FormField';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCheckbox } from '../../components/ui/TechnicalCheckbox';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { ApiError } from '../../services/apiClient';
import { createTenant, updateTenant } from '../../services/adminService';
import type { TenantItem } from '../../types/admin';
import styles from './AdminForm.module.css';

interface TenantModalProps {
  editingTenant: TenantItem | null;
  onClose: () => void;
  onSaved: (message: string) => void;
}

export function TenantModal({ editingTenant, onClose, onSaved }: TenantModalProps) {
  const [code, setCode] = useState(editingTenant?.code ?? '');
  const [name, setName] = useState(editingTenant?.name ?? '');
  const [taxId, setTaxId] = useState(editingTenant?.taxId ?? '');
  const [isActive, setIsActive] = useState(editingTenant?.isActive ?? true);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);

    if (!editingTenant && !code.trim()) {
      setErrorMessage('El código del estudio es obligatorio.');
      return;
    }

    if (!name.trim()) {
      setErrorMessage('El nombre del estudio es obligatorio.');
      return;
    }

    setSaving(true);
    try {
      if (editingTenant) {
        await updateTenant(editingTenant.id, {
          name: name.trim(),
          taxId: taxId.trim() || null,
          isActive,
        });
        onSaved(`Estudio ${editingTenant.code} actualizado.`);
      } else {
        const normalizedCode = code.trim().toUpperCase();
        await createTenant({
          code: normalizedCode,
          name: name.trim(),
          taxId: taxId.trim() || null,
        });
        onSaved(`Estudio ${normalizedCode} creado correctamente.`);
      }
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al guardar el estudio.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <TechnicalModal
      title={editingTenant ? 'Editar Estudio' : 'Nuevo Estudio'}
      code={editingTenant ? editingTenant.code : 'TENANT'}
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          <TechnicalButton type="submit" form="tenant-form" variant="primary" disabled={saving}>
            {saving ? 'Guardando...' : 'Guardar'}
          </TechnicalButton>
        </>
      }
    >
      <form id="tenant-form" className={styles.form} onSubmit={(e) => void handleSubmit(e)}>
        {!editingTenant ? (
          <FormField label="Código del estudio" htmlFor="tenant-code" required>
            <TechnicalInput
              id="tenant-code"
              mono
              value={code}
              onChange={(e) => setCode(e.target.value)}
              placeholder="EST-002"
            />
          </FormField>
        ) : null}

        <FormField label="Razón social / Nombre del estudio" htmlFor="tenant-name" required>
          <TechnicalInput
            id="tenant-name"
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="Estudio de Arquitectura S.R.L."
          />
        </FormField>

        <FormField label="CUIT / Identificación fiscal (opcional)" htmlFor="tenant-taxid">
          <TechnicalInput
            id="tenant-taxid"
            mono
            value={taxId}
            onChange={(e) => setTaxId(e.target.value)}
            placeholder="30-12345678-9"
          />
        </FormField>

        {editingTenant ? (
          <div className={styles.checkboxRow}>
            <TechnicalCheckbox
              checked={isActive}
              label="Estudio activo"
              onChange={setIsActive}
            />
          </div>
        ) : null}

        {errorMessage ? (
          <div className={styles.errorBox} role="alert">
            {errorMessage}
          </div>
        ) : null}
      </form>
    </TechnicalModal>
  );
}
