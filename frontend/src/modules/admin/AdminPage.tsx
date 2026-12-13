import { useCallback, useEffect, useMemo, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { TopRibbon, type RibbonTabDefinition } from '../../components/ribbon/TopRibbon';
import { DataField } from '../../components/ui/DataField';
import { FormField } from '../../components/ui/FormField';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCard } from '../../components/ui/TechnicalCard';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { ToastNotification, type ToastMessage } from '../../components/ui/ToastNotification';
import { WorkspaceSheet } from '../../components/ui/WorkspaceSheet';
import { ApiError } from '../../services/apiClient';
import {
  fetchAuditLogs,
  fetchTenants,
  fetchUsers,
  setTenantStatus,
  setUserStatus,
} from '../../services/adminService';
import type { AdminUserItem, AuditLogItem, TenantItem } from '../../types/admin';
import { useAuth } from '../auth/useAuth';
import { CatalogModule } from '../catalog/CatalogModule';
import { TenantModal } from './TenantModal';
import { UserModal } from './UserModal';
import styles from './AdminPage.module.css';

type AdminTab = 'tenants' | 'users' | 'catalog' | 'audit';

export function AdminPage() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();

  const [activeTab, setActiveTab] = useState<AdminTab>('tenants');
  const [tenants, setTenants] = useState<TenantItem[]>([]);
  const [users, setUsers] = useState<AdminUserItem[]>([]);
  const [auditLogs, setAuditLogs] = useState<AuditLogItem[]>([]);
  const [loading, setLoading] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [toast, setToast] = useState<ToastMessage | null>(null);

  const [tenantModalOpen, setTenantModalOpen] = useState(false);
  const [editingTenant, setEditingTenant] = useState<TenantItem | null>(null);

  const [userModalOpen, setUserModalOpen] = useState(false);
  const [editingUser, setEditingUser] = useState<AdminUserItem | null>(null);

  const [filterFromDate, setFilterFromDate] = useState('');
  const [filterToDate, setFilterToDate] = useState('');
  const [filterUserEmail, setFilterUserEmail] = useState('');

  const loadData = useCallback(async () => {
    setLoading(true);
    setErrorMessage(null);
    try {
      const [tenantList, userList, logList] = await Promise.all([
        fetchTenants(),
        fetchUsers(),
        fetchAuditLogs({
          fromUtc: filterFromDate ? `${filterFromDate}T00:00:00Z` : undefined,
          toUtc: filterToDate ? `${filterToDate}T23:59:59Z` : undefined,
          userEmail: filterUserEmail.trim() || undefined,
          limit: 100,
        }),
      ]);
      setTenants(tenantList);
      setUsers(userList);
      setAuditLogs(logList);
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError
          ? error.message
          : 'No fue posible cargar los datos de administración.',
      );
    } finally {
      setLoading(false);
    }
  }, [filterFromDate, filterToDate, filterUserEmail]);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  const handleToggleTenantStatus = async (tenant: TenantItem) => {
    setErrorMessage(null);
    try {
      await setTenantStatus(tenant.id, !tenant.isActive);
      setToast({
        code: tenant.code,
        message: `Estudio ${!tenant.isActive ? 'activado' : 'suspendido'}.`,
      });
      await loadData();
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al actualizar estado.');
    }
  };

  const handleToggleUserStatus = async (targetUser: AdminUserItem) => {
    setErrorMessage(null);
    try {
      await setUserStatus(targetUser.id, !targetUser.isActive);
      setToast({
        code: 'USER',
        message: `Usuario ${targetUser.email} ${!targetUser.isActive ? 'activado' : 'suspendido'}.`,
      });
      await loadData();
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al actualizar estado.');
    }
  };

  const handleAuditFilterSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    void loadData();
  };

  const handleLogout = useCallback(async () => {
    await logout();
    navigate('/login', { replace: true });
  }, [logout, navigate]);

  const adminTabs = useMemo<RibbonTabDefinition[]>(() => {
    const sharedGroups = [
      {
        id: 'alta',
        label: 'Gestión',
        commands: [
          {
            id: 'new-tenant',
            label: 'Nuevo estudio',
            icon: 'plus' as const,
            enabled: true,
            onClick: () => {
              setEditingTenant(null);
              setTenantModalOpen(true);
            },
          },
          {
            id: 'new-user',
            label: 'Nuevo usuario',
            icon: 'plus' as const,
            enabled: true,
            onClick: () => {
              setEditingUser(null);
              setUserModalOpen(true);
            },
          },
        ],
      },
      {
        id: 'navigation',
        label: 'Navegación',
        commands: [
          {
            id: 'go-workspace',
            label: 'Espacio obra',
            icon: 'studio' as const,
            enabled: true,
            onClick: () => navigate('/app'),
          },
          {
            id: 'refresh',
            label: 'Actualizar',
            icon: 'refresh' as const,
            enabled: true,
            onClick: () => void loadData(),
          },
          {
            id: 'logout',
            label: 'Cerrar sesión',
            icon: 'logout' as const,
            enabled: true,
            onClick: () => void handleLogout(),
          },
        ],
      },
    ];

    return [
      { id: 'tenants', label: 'ESTUDIOS (TENANTS)', groups: sharedGroups },
      { id: 'users', label: 'USUARIOS', groups: sharedGroups },
      { id: 'catalog', label: 'BIBLIOTECA MAESTRA', groups: sharedGroups },
      { id: 'audit', label: 'AUDITORÍA', groups: sharedGroups },
    ];
  }, [handleLogout, loadData, navigate]);

  const sheetTitle =
    activeTab === 'tenants'
      ? 'Estudios de Arquitectura (Tenants)'
      : activeTab === 'users'
        ? 'Usuarios de la Plataforma'
        : activeTab === 'catalog'
          ? 'Biblioteca Maestra Global (Presets e Insumos)'
          : 'Visor de Logs de Auditoría';

  const sheetMeta =
    activeTab === 'tenants'
      ? `TOTAL: ${tenants.length}`
      : activeTab === 'users'
        ? `TOTAL: ${users.length}`
        : activeTab === 'catalog'
          ? 'ÁMBITO: GLOBAL'
          : `REGISTROS: ${auditLogs.length}`;

  return (
    <div className={styles.shell}>
      <TopRibbon
        brandTitle="ARCHIPLAN"
        brandSubtitle="Panel de Administración SaaS"
        userMeta={`ADMIN · ${user?.email ?? ''}`}
        tabs={adminTabs}
        activeTabId={activeTab}
        onSelectTab={(id) => setActiveTab(id as AdminTab)}
        showAdminButton
        adminButtonActive
        onAdminClick={() => setActiveTab('tenants')}
        onLogoutClick={() => void handleLogout()}
      />

      <WorkspaceSheet title={sheetTitle} meta={sheetMeta} layout="single">
        {errorMessage ? (
          <div className={styles.errorBanner} role="alert">
            {errorMessage}
          </div>
        ) : null}

        {activeTab === 'tenants' ? (
          loading && tenants.length === 0 ? (
            <div className={styles.emptyState}>Cargando estudios...</div>
          ) : tenants.length === 0 ? (
            <div className={styles.emptyState}>No hay estudios registrados.</div>
          ) : (
            tenants.map((tenant) => (
              <TechnicalCard
                key={tenant.id}
                code={tenant.code}
                title={tenant.name}
                headerRight={
                  <StatusBadge
                    label={tenant.isActive ? 'ACTIVO' : 'SUSPENDIDO'}
                    variant={tenant.isActive ? 'solid' : 'subtle'}
                  />
                }
                actions={
                  <>
                    <TechnicalButton
                      variant="secondary"
                      size="sm"
                      onClick={() => {
                        setEditingTenant(tenant);
                        setTenantModalOpen(true);
                      }}
                    >
                      Editar
                    </TechnicalButton>
                    <TechnicalButton
                      variant={tenant.isActive ? 'danger' : 'secondary'}
                      size="sm"
                      onClick={() => void handleToggleTenantStatus(tenant)}
                    >
                      {tenant.isActive ? 'Suspender' : 'Activar'}
                    </TechnicalButton>
                  </>
                }
              >
                <div className={styles.metaGrid}>
                  <DataField label="CUIT / ID Fiscal" value={tenant.taxId ?? '—'} mono />
                  <DataField label="Fecha de alta (UTC)" value={tenant.createdAtUtc} mono />
                </div>
              </TechnicalCard>
            ))
          )
        ) : null}

        {activeTab === 'users' ? (
          loading && users.length === 0 ? (
            <div className={styles.emptyState}>Cargando usuarios...</div>
          ) : users.length === 0 ? (
            <div className={styles.emptyState}>No hay usuarios registrados.</div>
          ) : (
            users.map((item) => {
              const isCurrentAdmin = item.id === user?.id;
              return (
                <TechnicalCard
                  key={item.id}
                  code={item.role === 'Admin' ? 'ADMIN' : item.tenantCode ?? 'PROF'}
                  title={item.fullName}
                  headerRight={
                    <StatusBadge
                      label={item.isActive ? 'ACTIVO' : 'SUSPENDIDO'}
                      variant={item.isActive ? 'solid' : 'subtle'}
                    />
                  }
                  actions={
                    <>
                      <TechnicalButton
                        variant="secondary"
                        size="sm"
                        onClick={() => {
                          setEditingUser(item);
                          setUserModalOpen(true);
                        }}
                      >
                        Editar
                      </TechnicalButton>
                      <TechnicalButton
                        variant={item.isActive ? 'danger' : 'secondary'}
                        size="sm"
                        disabled={isCurrentAdmin && item.isActive}
                        onClick={() => void handleToggleUserStatus(item)}
                      >
                        {item.isActive ? 'Suspender' : 'Activar'}
                      </TechnicalButton>
                    </>
                  }
                >
                  <div className={styles.metaGrid}>
                    <DataField label="Correo" value={item.email} mono />
                    <DataField
                      label="Rol"
                      value={item.role === 'Admin' ? 'Administrador' : 'Profesional'}
                    />
                    <DataField label="Estudio" value={item.tenantName ?? 'Plataforma Global'} />
                  </div>
                </TechnicalCard>
              );
            })
          )
        ) : null}

        {activeTab === 'catalog' ? (
          <CatalogModule
            canEditGlobal
            defaultWriteScope="global"
            onNotify={(code, message) => setToast({ code, message })}
          />
        ) : null}

        {activeTab === 'audit' ? (
          <>
            <form className={styles.filterBar} onSubmit={handleAuditFilterSubmit}>
              <FormField label="Fecha desde (UTC)" htmlFor="audit-from">
                <TechnicalInput
                  id="audit-from"
                  type="date"
                  mono
                  value={filterFromDate}
                  onChange={(e) => setFilterFromDate(e.target.value)}
                />
              </FormField>

              <FormField label="Fecha hasta (UTC)" htmlFor="audit-to">
                <TechnicalInput
                  id="audit-to"
                  type="date"
                  mono
                  value={filterToDate}
                  onChange={(e) => setFilterToDate(e.target.value)}
                />
              </FormField>

              <FormField label="Correo de usuario" htmlFor="audit-email">
                <TechnicalInput
                  id="audit-email"
                  type="text"
                  value={filterUserEmail}
                  onChange={(e) => setFilterUserEmail(e.target.value)}
                  placeholder="admin@archiplan.local"
                />
              </FormField>

              <TechnicalButton type="submit" variant="primary" size="md">
                Aplicar filtros
              </TechnicalButton>
            </form>

            {auditLogs.length === 0 ? (
              <div className={styles.emptyState}>
                No se encontraron eventos para los filtros seleccionados.
              </div>
            ) : (
              auditLogs.map((log) => (
                <TechnicalCard
                  key={log.id}
                  code={log.action}
                  title={log.entityType}
                  headerRight={<StatusBadge label={log.occurredAtUtc} variant="outline" />}
                >
                  <div className={styles.metaGrid}>
                    <DataField label="Usuario" value={log.userEmail ?? 'Sistema'} mono />
                    <DataField label="Detalle" value={log.details ?? '—'} />
                  </div>
                </TechnicalCard>
              ))
            )}
          </>
        ) : null}
      </WorkspaceSheet>

      {tenantModalOpen ? (
        <TenantModal
          editingTenant={editingTenant}
          onClose={() => setTenantModalOpen(false)}
          onSaved={(message) => {
            setTenantModalOpen(false);
            setToast({ code: 'TENANT', message });
            void loadData();
          }}
        />
      ) : null}

      {userModalOpen ? (
        <UserModal
          editingUser={editingUser}
          tenants={tenants}
          onClose={() => setUserModalOpen(false)}
          onSaved={(message) => {
            setUserModalOpen(false);
            setToast({ code: 'USER', message });
            void loadData();
          }}
        />
      ) : null}

      <ToastNotification toast={toast} onDismiss={() => setToast(null)} />
    </div>
  );
}
