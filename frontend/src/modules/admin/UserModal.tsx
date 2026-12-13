import { useState, type FormEvent } from 'react';
import { FormField } from '../../components/ui/FormField';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCheckbox } from '../../components/ui/TechnicalCheckbox';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import { createUser, updateUser } from '../../services/adminService';
import type { AdminUserItem, TenantItem } from '../../types/admin';
import type { UserRole } from '../../types/auth';
import styles from './AdminForm.module.css';

interface UserModalProps {
  editingUser: AdminUserItem | null;
  tenants: TenantItem[];
  onClose: () => void;
  onSaved: (message: string) => void;
}

export function UserModal({ editingUser, tenants, onClose, onSaved }: UserModalProps) {
  const [email, setEmail] = useState(editingUser?.email ?? '');
  const [fullName, setFullName] = useState(editingUser?.fullName ?? '');
  const [role, setRole] = useState<UserRole>(editingUser?.role ?? 'Professional');
  const [tenantId, setTenantId] = useState<string>(editingUser?.tenantId ?? tenants[0]?.id ?? '');
  const [password, setPassword] = useState('');
  const [isActive, setIsActive] = useState(editingUser?.isActive ?? true);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);

    if (!editingUser && !email.trim()) {
      setErrorMessage('El correo electrónico es obligatorio.');
      return;
    }

    if (!fullName.trim()) {
      setErrorMessage('El nombre completo es obligatorio.');
      return;
    }

    if (role === 'Professional' && !tenantId) {
      setErrorMessage('Debe asignar un estudio a los usuarios profesionales.');
      return;
    }

    if (!editingUser && password.length < 8) {
      setErrorMessage('La contraseña inicial debe tener al menos 8 caracteres.');
      return;
    }

    setSaving(true);
    try {
      const resolvedTenantId = role === 'Admin' ? null : tenantId;
      if (editingUser) {
        await updateUser(editingUser.id, {
          fullName: fullName.trim(),
          role,
          tenantId: resolvedTenantId,
          isActive,
          newPassword: password.trim() || null,
        });
        onSaved(`Usuario ${editingUser.email} actualizado.`);
      } else {
        await createUser({
          email: email.trim(),
          fullName: fullName.trim(),
          password,
          role,
          tenantId: resolvedTenantId,
        });
        onSaved(`Usuario ${email.trim()} creado correctamente.`);
      }
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al guardar el usuario.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <TechnicalModal
      title={editingUser ? 'Editar Usuario' : 'Nuevo Usuario'}
      code={editingUser ? editingUser.role.toUpperCase() : 'USER'}
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          <TechnicalButton type="submit" form="user-form" variant="primary" disabled={saving}>
            {saving ? 'Guardando...' : 'Guardar'}
          </TechnicalButton>
        </>
      }
    >
      <form id="user-form" className={styles.form} onSubmit={(e) => void handleSubmit(e)}>
        {!editingUser ? (
          <FormField label="Correo electrónico" htmlFor="user-email" required>
            <TechnicalInput
              id="user-email"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder="profesional@estudio.com"
            />
          </FormField>
        ) : null}

        <FormField label="Nombre completo" htmlFor="user-fullname" required>
          <TechnicalInput
            id="user-fullname"
            value={fullName}
            onChange={(e) => setFullName(e.target.value)}
            placeholder="Arq. María López"
          />
        </FormField>

        <FormField label="Rol" htmlFor="user-role" required>
          <TechnicalSelect
            id="user-role"
            value={role}
            onChange={(e) => setRole(e.target.value as UserRole)}
          >
            <option value="Professional">Profesional (Estudio)</option>
            <option value="Admin">Administrador de Plataforma</option>
          </TechnicalSelect>
        </FormField>

        {role === 'Professional' ? (
          <FormField label="Estudio asignado (Tenant)" htmlFor="user-tenant" required>
            <TechnicalSelect
              id="user-tenant"
              value={tenantId}
              onChange={(e) => setTenantId(e.target.value)}
            >
              <option value="">Seleccione un estudio</option>
              {tenants.map((tenant) => (
                <option key={tenant.id} value={tenant.id}>
                  {tenant.code} — {tenant.name}
                </option>
              ))}
            </TechnicalSelect>
          </FormField>
        ) : null}

        <FormField
          label={
            editingUser ? 'Nueva contraseña (opcional)' : 'Contraseña inicial (mín. 8 caracteres)'
          }
          htmlFor="user-password"
          required={!editingUser}
        >
          <TechnicalInput
            id="user-password"
            type="password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            placeholder="••••••••"
          />
        </FormField>

        {editingUser ? (
          <div className={styles.checkboxRow}>
            <TechnicalCheckbox
              checked={isActive}
              label="Usuario activo"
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
