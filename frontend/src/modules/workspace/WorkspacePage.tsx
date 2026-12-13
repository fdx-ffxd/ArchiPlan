import { useCallback, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { TopRibbon } from '../../components/ribbon/TopRibbon';
import { ConfirmDialog } from '../../components/ui/ConfirmDialog';
import { ToastNotification, type ToastMessage } from '../../components/ui/ToastNotification';
import { WorkspaceSheet } from '../../components/ui/WorkspaceSheet';
import type { CurrencyDisplayMode } from '../../types/budget';
import type { BudgetViewMode } from '../../types/financials';
import type { PlanningSubView } from '../../types/planning';
import { useAuth } from '../auth/useAuth';
import { BudgetModule } from '../budget/BudgetModule';
import { CatalogModule, type CatalogSubView } from '../catalog/CatalogModule';
import { CertificatesModule } from '../certificates/CertificatesModule';
import { CostsIndicesModule } from '../economics/CostsIndicesModule';
import { ExportModule } from '../export/ExportModule';
import { PlanningModule } from '../planning/PlanningModule';
import { ResourceExplosionView } from '../procurement/ResourceExplosionView';
import { SuppliersModule } from '../procurement/SuppliersModule';
import { ProjectsModule } from '../projects/ProjectsModule';
import {
  buildWorkspaceRibbonTabs,
  WORKSPACE_TAB_REGISTRY,
  type WorkspaceTabId,
} from './workspaceCapabilities';
import styles from './WorkspacePage.module.css';

export function WorkspacePage() {
  const { user, isAdmin, logout } = useAuth();
  const navigate = useNavigate();

  const [activeTabId, setActiveTabId] = useState<WorkspaceTabId>('projects');
  const [activeProjectId, setActiveProjectId] = useState<string | null>(null);
  const [activeVersionId, setActiveVersionId] = useState<string | null>(null);
  const [currencyMode, setCurrencyMode] = useState<CurrencyDisplayMode>('LOCAL');
  const [budgetViewMode, setBudgetViewMode] = useState<BudgetViewMode>('PROFESSIONAL');
  const [budgetVarianceActive, setBudgetVarianceActive] = useState(false);
  const [activeBudgetIsDraft, setActiveBudgetIsDraft] = useState(true);

  const [catalogSubView, setCatalogSubView] = useState<CatalogSubView | 'explosion' | 'suppliers'>(
    'presets',
  );
  const [newProjectNonce, setNewProjectNonce] = useState(0);
  const [studioProfileNonce, setStudioProfileNonce] = useState(0);
  const [openCatalogPickerNonce, setOpenCatalogPickerNonce] = useState(0);
  const [newBudgetChapterNonce, setNewBudgetChapterNonce] = useState(0);
  const [openIndirectsNonce, setOpenIndirectsNonce] = useState(0);
  const [refreshBudgetNonce, setRefreshBudgetNonce] = useState(0);
  const [newResourceNonce, setNewResourceNonce] = useState(0);
  const [importExportNonce, setImportExportNonce] = useState(0);
  const [openExchangeRateNonce, setOpenExchangeRateNonce] = useState(0);
  const [openPriceIndexNonce, setOpenPriceIndexNonce] = useState(0);
  const [openIndexationNonce, setOpenIndexationNonce] = useState(0);
  const [openEconomicsTransferNonce, setOpenEconomicsTransferNonce] = useState(0);
  const [openNewCertificateNonce, setOpenNewCertificateNonce] = useState(0);
  const [planningSubView, setPlanningSubView] = useState<PlanningSubView>('gantt');
  const [openNewTaskNonce, setOpenNewTaskNonce] = useState(0);
  const [openAutoGenerateGanttNonce, setOpenAutoGenerateGanttNonce] = useState(0);
  const [triggerPdfClientNonce, setTriggerPdfClientNonce] = useState(0);
  const [triggerPdfProfessionalNonce, setTriggerPdfProfessionalNonce] = useState(0);
  const [triggerExcelNonce, setTriggerExcelNonce] = useState(0);

  const [logoutDialogOpen, setLogoutDialogOpen] = useState(false);
  const [loggingOut, setLoggingOut] = useState(false);
  const [toast, setToast] = useState<ToastMessage | null>(null);

  const hasTenantScope = Boolean(user?.tenantId);

  const resetTransientNonces = useCallback(() => {
    setNewProjectNonce(0);
    setStudioProfileNonce(0);
    setOpenCatalogPickerNonce(0);
    setNewBudgetChapterNonce(0);
    setOpenIndirectsNonce(0);
    setRefreshBudgetNonce(0);
    setNewResourceNonce(0);
    setImportExportNonce(0);
    setOpenExchangeRateNonce(0);
    setOpenPriceIndexNonce(0);
    setOpenIndexationNonce(0);
    setOpenEconomicsTransferNonce(0);
    setOpenNewCertificateNonce(0);
    setOpenNewTaskNonce(0);
    setOpenAutoGenerateGanttNonce(0);
    setTriggerPdfClientNonce(0);
    setTriggerPdfProfessionalNonce(0);
    setTriggerExcelNonce(0);
  }, []);

  const ribbonTabs = useMemo(
    () =>
      buildWorkspaceRibbonTabs({
        hasTenantScope,
        budgetViewMode,
        budgetVarianceActive,
        activeBudgetIsDraft,
        onSelectProjects: () => {
          resetTransientNonces();
          setActiveTabId('projects');
        },
        onNewProject: () => {
          resetTransientNonces();
          setActiveTabId('projects');
          setNewProjectNonce((n) => n + 1);
        },
        onOpenStudioProfile: () => {
          resetTransientNonces();
          setActiveTabId('projects');
          setStudioProfileNonce((n) => n + 1);
        },
        onRequestLogout: () => setLogoutDialogOpen(true),
        onShowBudgetTree: () => {
          resetTransientNonces();
          setBudgetViewMode('PROFESSIONAL');
          setBudgetVarianceActive(false);
          setActiveTabId('budget');
        },
        onShowBudgetVariance: () => {
          resetTransientNonces();
          setBudgetViewMode('PROFESSIONAL');
          setBudgetVarianceActive(true);
          setActiveTabId('budget');
        },
        onOpenCatalogPicker: () => {
          resetTransientNonces();
          setBudgetViewMode('PROFESSIONAL');
          setBudgetVarianceActive(false);
          setActiveTabId('budget');
          setOpenCatalogPickerNonce((n) => n + 1);
        },
        onNewBudgetChapter: () => {
          resetTransientNonces();
          setBudgetViewMode('PROFESSIONAL');
          setBudgetVarianceActive(false);
          setActiveTabId('budget');
          setNewBudgetChapterNonce((n) => n + 1);
        },
        onRefreshBudgetTree: () => {
          resetTransientNonces();
          setActiveTabId('budget');
          setRefreshBudgetNonce((n) => n + 1);
        },
        onOpenIndirectsAndFees: () => {
          resetTransientNonces();
          setOpenIndirectsNonce((n) => n + 1);
        },
        onSelectViewMode: (mode) => {
          resetTransientNonces();
          setBudgetVarianceActive(false);
          setBudgetViewMode(mode);
          setActiveTabId('budget');
        },
        onShowCatalogPresets: () => {
          resetTransientNonces();
          setActiveTabId('catalog');
          setCatalogSubView('presets');
        },
        onShowCatalogResources: () => {
          resetTransientNonces();
          setActiveTabId('catalog');
          setCatalogSubView('resources');
        },
        onShowResourceExplosion: () => {
          resetTransientNonces();
          setActiveTabId('catalog');
          setCatalogSubView('explosion');
        },
        onShowSuppliers: () => {
          resetTransientNonces();
          setActiveTabId('catalog');
          setCatalogSubView('suppliers');
        },
        onNewCatalogResource: () => {
          resetTransientNonces();
          setActiveTabId('catalog');
          setCatalogSubView('resources');
          setNewResourceNonce((n) => n + 1);
        },
        onOpenCatalogImportExport: () => {
          resetTransientNonces();
          setActiveTabId('catalog');
          if (catalogSubView === 'explosion' || catalogSubView === 'suppliers') {
            setCatalogSubView('presets');
          }
          setImportExportNonce((n) => n + 1);
        },
        onOpenExchangeRates: () => {
          resetTransientNonces();
          setActiveTabId('costs');
          setOpenExchangeRateNonce((n) => n + 1);
        },
        onOpenPriceIndices: () => {
          resetTransientNonces();
          setActiveTabId('costs');
          setOpenPriceIndexNonce((n) => n + 1);
        },
        onOpenIndexationWizard: () => {
          resetTransientNonces();
          setActiveTabId('costs');
          setOpenIndexationNonce((n) => n + 1);
        },
        onOpenEconomicsTransfer: () => {
          resetTransientNonces();
          setActiveTabId('costs');
          setOpenEconomicsTransferNonce((n) => n + 1);
        },
        onNewCertificate: () => {
          resetTransientNonces();
          setActiveTabId('certificates');
          setOpenNewCertificateNonce((n) => n + 1);
        },
        planningSubView,
        onShowGantt: () => {
          resetTransientNonces();
          setActiveTabId('planning');
          setPlanningSubView('gantt');
        },
        onShowWorkforceHistogram: () => {
          resetTransientNonces();
          setActiveTabId('planning');
          setPlanningSubView('histogram');
        },
        onShowInvestmentCurve: () => {
          resetTransientNonces();
          setActiveTabId('planning');
          setPlanningSubView('curve');
        },
        onNewScheduleTask: () => {
          resetTransientNonces();
          setActiveTabId('planning');
          setPlanningSubView('gantt');
          setOpenNewTaskNonce((n) => n + 1);
        },
        onAutoGenerateGantt: () => {
          resetTransientNonces();
          setActiveTabId('planning');
          setPlanningSubView('gantt');
          setOpenAutoGenerateGanttNonce((n) => n + 1);
        },
        onExportPdfClient: () => {
          resetTransientNonces();
          setActiveTabId('export');
          setTriggerPdfClientNonce((n) => n + 1);
        },
        onExportPdfProfessional: () => {
          resetTransientNonces();
          setActiveTabId('export');
          setTriggerPdfProfessionalNonce((n) => n + 1);
        },
        onExportExcel: () => {
          resetTransientNonces();
          setActiveTabId('export');
          setTriggerExcelNonce((n) => n + 1);
        },
        onOpenExportPanel: () => {
          resetTransientNonces();
          setActiveTabId('export');
        },
      }),
    [
      hasTenantScope,
      budgetViewMode,
      budgetVarianceActive,
      activeBudgetIsDraft,
      catalogSubView,
      planningSubView,
      resetTransientNonces,
    ],
  );

  const activeMeta = WORKSPACE_TAB_REGISTRY[activeTabId];

  const handleConfirmLogout = async () => {
    setLoggingOut(true);
    try {
      await logout();
      navigate('/login', { replace: true });
    } finally {
      setLoggingOut(false);
    }
  };

  return (
    <div className={styles.shell}>
      <TopRibbon
        brandTitle="ARCHIPLAN"
        brandSubtitle="Entorno técnico de presupuestos y control de obras"
        userMeta={`${user?.tenantCode ?? 'GLOBAL'} · ${user?.email ?? ''}`}
        tabs={ribbonTabs}
        activeTabId={activeTabId}
        onSelectTab={(id) => {
          resetTransientNonces();
          setActiveTabId(id as WorkspaceTabId);
        }}
        showAdminButton={isAdmin}
        onAdminClick={() => navigate('/admin')}
        onLogoutClick={() => setLogoutDialogOpen(true)}
      />

      <WorkspaceSheet
        title={activeMeta.label}
        meta={`${activeMeta.code} · ${activeMeta.status}`}
        layout="single"
      >
        {activeTabId === 'projects' ? (
          <ProjectsModule
            hasTenantScope={hasTenantScope}
            openNewProjectNonce={newProjectNonce}
            openStudioProfileNonce={studioProfileNonce}
            onOpenBudgetApu={(projectId, versionId) => {
              resetTransientNonces();
              setActiveProjectId(projectId);
              setActiveVersionId(versionId);
              setActiveTabId('budget');
            }}
            onNotify={(code, message) => setToast({ code, message, variant: 'info' })}
          />
        ) : activeTabId === 'budget' ? (
          <BudgetModule
            initialProjectId={activeProjectId}
            initialVersionId={activeVersionId}
            openCatalogPickerNonce={openCatalogPickerNonce}
            openNewChapterNonce={newBudgetChapterNonce}
            openIndirectsNonce={openIndirectsNonce}
            refreshNonce={refreshBudgetNonce}
            viewMode={budgetViewMode}
            showVarianceView={budgetVarianceActive}
            currencyMode={currencyMode}
            onCurrencyModeChange={setCurrencyMode}
            onDraftStateChange={setActiveBudgetIsDraft}
            onOpenExchangeRate={(projectId, versionId) => {
              resetTransientNonces();
              setActiveProjectId(projectId);
              setActiveVersionId(versionId);
              setActiveTabId('costs');
              setOpenExchangeRateNonce((n) => n + 1);
            }}
            onNotify={(code, message) => setToast({ code, message, variant: 'info' })}
          />
        ) : activeTabId === 'catalog' ? (
          catalogSubView === 'explosion' ? (
            <ResourceExplosionView
              initialProjectId={activeProjectId}
              initialVersionId={activeVersionId}
            />
          ) : catalogSubView === 'suppliers' ? (
            <SuppliersModule
              initialProjectId={activeProjectId}
              initialVersionId={activeVersionId}
              onNotify={(code, message) => setToast({ code, message, variant: 'info' })}
            />
          ) : (
            <CatalogModule
              canEditGlobal={isAdmin}
              defaultWriteScope={isAdmin && !user?.tenantId ? 'global' : 'tenant'}
              activeSubView={catalogSubView}
              onSubViewChange={setCatalogSubView}
              openNewResourceNonce={newResourceNonce}
              openImportExportNonce={importExportNonce}
              showLocalActions={false}
              onNotify={(code, message) => setToast({ code, message, variant: 'info' })}
            />
          )
        ) : activeTabId === 'costs' ? (
          <CostsIndicesModule
            initialProjectId={activeProjectId}
            initialVersionId={activeVersionId}
            canWriteGlobal={isAdmin}
            defaultScope={isAdmin && !user?.tenantId ? 'global' : 'tenant'}
            currencyMode={currencyMode}
            onCurrencyModeChange={setCurrencyMode}
            openExchangeRateNonce={openExchangeRateNonce}
            openPriceIndexNonce={openPriceIndexNonce}
            openIndexationNonce={openIndexationNonce}
            openTransferNonce={openEconomicsTransferNonce}
            openIndirectsNonce={openIndirectsNonce}
            onNotify={(code, message) => setToast({ code, message, variant: 'info' })}
          />
        ) : activeTabId === 'certificates' ? (
          <CertificatesModule
            initialProjectId={activeProjectId}
            openNewCertificateNonce={openNewCertificateNonce}
            onNotify={(code, message) => setToast({ code, message, variant: 'info' })}
          />
        ) : activeTabId === 'planning' ? (
          <PlanningModule
            initialProjectId={activeProjectId}
            initialVersionId={activeVersionId}
            activeSubView={planningSubView}
            onSubViewChange={setPlanningSubView}
            openNewTaskNonce={openNewTaskNonce}
            openAutoGenerateNonce={openAutoGenerateGanttNonce}
            onNotify={(code, message) => setToast({ code, message, variant: 'info' })}
          />
        ) : (
          <ExportModule
            initialProjectId={activeProjectId}
            initialVersionId={activeVersionId}
            triggerPdfClientNonce={triggerPdfClientNonce}
            triggerPdfProfessionalNonce={triggerPdfProfessionalNonce}
            triggerExcelNonce={triggerExcelNonce}
            onNotify={(code, message) => setToast({ code, message, variant: 'info' })}
          />
        )}
      </WorkspaceSheet>

      {logoutDialogOpen ? (
        <ConfirmDialog
          title="Cerrar Sesión"
          message="Se revocará el token de actualización activo en el servidor y volverá a la pantalla de acceso."
          confirmLabel="Cerrar sesión"
          busy={loggingOut}
          onCancel={() => setLogoutDialogOpen(false)}
          onConfirm={() => void handleConfirmLogout()}
        />
      ) : null}

      <ToastNotification toast={toast} onDismiss={() => setToast(null)} />
    </div>
  );
}
