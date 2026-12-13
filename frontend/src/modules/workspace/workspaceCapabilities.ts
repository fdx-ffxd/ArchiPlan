import type { RibbonTabDefinition } from '../../components/ribbon/TopRibbon';
import type { BudgetViewMode } from '../../types/financials';
import type { PlanningSubView } from '../../types/planning';

export type WorkspaceTabId =
  | 'projects'
  | 'budget'
  | 'catalog'
  | 'costs'
  | 'certificates'
  | 'planning'
  | 'export';

interface WorkspaceTabMeta {
  id: WorkspaceTabId;
  code: string;
  label: string;
  status: string;
}

export const WORKSPACE_TAB_REGISTRY: Record<WorkspaceTabId, WorkspaceTabMeta> = {
  projects: {
    id: 'projects',
    code: 'MOD-01',
    label: 'INICIO / PROYECTOS',
    status: 'ACTIVO',
  },
  budget: {
    id: 'budget',
    code: 'MOD-02',
    label: 'PRESUPUESTO Y APU',
    status: 'ACTIVO',
  },
  catalog: {
    id: 'catalog',
    code: 'MOD-03',
    label: 'CATÁLOGO Y PROVEEDORES',
    status: 'ACTIVO',
  },
  costs: {
    id: 'costs',
    code: 'MOD-04',
    label: 'COSTOS E ÍNDICES',
    status: 'ACTIVO',
  },
  certificates: {
    id: 'certificates',
    code: 'MOD-05',
    label: 'CERTIFICADOS',
    status: 'ACTIVO',
  },
  planning: {
    id: 'planning',
    code: 'MOD-06',
    label: 'PLANIFICACIÓN Y CURVAS',
    status: 'ACTIVO',
  },
  export: {
    id: 'export',
    code: 'MOD-07',
    label: 'EXPORTACIÓN',
    status: 'ACTIVO',
  },
};

interface WorkspaceRibbonCallbacks {
  hasTenantScope: boolean;
  budgetViewMode: BudgetViewMode;
  budgetVarianceActive?: boolean;
  activeBudgetIsDraft?: boolean;
  onSelectProjects: () => void;
  onNewProject: () => void;
  onOpenStudioProfile: () => void;
  onRequestLogout: () => void;
  onShowBudgetTree: () => void;
  onShowBudgetVariance: () => void;
  onOpenCatalogPicker: () => void;
  onNewBudgetChapter: () => void;
  onRefreshBudgetTree: () => void;
  onOpenIndirectsAndFees: () => void;
  onSelectViewMode: (mode: BudgetViewMode) => void;
  onShowCatalogPresets: () => void;
  onShowCatalogResources: () => void;
  onShowResourceExplosion: () => void;
  onShowSuppliers: () => void;
  onNewCatalogResource: () => void;
  onOpenCatalogImportExport: () => void;
  onOpenExchangeRates: () => void;
  onOpenPriceIndices: () => void;
  onOpenIndexationWizard: () => void;
  onOpenEconomicsTransfer: () => void;
  onNewCertificate: () => void;
  planningSubView?: PlanningSubView;
  onShowGantt: () => void;
  onShowWorkforceHistogram?: () => void;
  onShowInvestmentCurve: () => void;
  onNewScheduleTask: () => void;
  onAutoGenerateGantt: () => void;
  onExportPdfClient: () => void;
  onExportPdfProfessional: () => void;
  onExportExcel: () => void;
  onOpenExportPanel: () => void;
}

export function buildWorkspaceRibbonTabs(
  callbacks: WorkspaceRibbonCallbacks,
): RibbonTabDefinition[] {
  return [
    {
      id: 'projects',
      label: WORKSPACE_TAB_REGISTRY.projects.label,
      groups: [
        {
          id: 'projects-ops',
          label: 'Proyectos',
          commands: [
            {
              id: 'projects-list',
              label: 'Proyectos',
              icon: 'project',
              enabled: true,
              active: true,
              onClick: callbacks.onSelectProjects,
            },
            {
              id: 'new-project',
              label: 'Nuevo proyecto',
              icon: 'plus',
              enabled: callbacks.hasTenantScope,
              title: callbacks.hasTenantScope
                ? 'Crear proyecto con clonación desde presets'
                : 'Requiere sesión asociada a un estudio (Tenant)',
              onClick: callbacks.onNewProject,
            },
          ],
        },
        {
          id: 'studio-panel',
          label: 'Estudio',
          commands: [
            {
              id: 'studio-profile',
              label: 'Config. Estudio',
              icon: 'studio',
              enabled: callbacks.hasTenantScope,
              title: callbacks.hasTenantScope
                ? 'Membrete, logotipo y condiciones comerciales estándar'
                : 'Requiere sesión asociada a un estudio (Tenant)',
              onClick: callbacks.onOpenStudioProfile,
            },
          ],
        },
        {
          id: 'session-ops',
          label: 'Sesión',
          commands: [
            {
              id: 'logout',
              label: 'Cerrar sesión',
              icon: 'logout',
              enabled: true,
              onClick: callbacks.onRequestLogout,
            },
          ],
        },
      ],
    },
    {
      id: 'budget',
      label: WORKSPACE_TAB_REGISTRY.budget.label,
      groups: [
        {
          id: 'apu-group',
          label: 'Análisis APU',
          commands: [
            {
              id: 'apu-structure',
              label: 'Rubros y APU',
              icon: 'apu',
              enabled: true,
              active: !callbacks.budgetVarianceActive && callbacks.budgetViewMode === 'PROFESSIONAL',
              onClick: callbacks.onShowBudgetTree,
            },
            {
              id: 'budget-variance',
              label: 'Control Real y Desviaciones',
              icon: 'curve',
              enabled: callbacks.hasTenantScope,
              active: Boolean(callbacks.budgetVarianceActive),
              onClick: callbacks.onShowBudgetVariance,
            },
            {
              id: 'budget-add-from-catalog',
              label: 'Agregar desde catálogo',
              icon: 'catalog',
              enabled: callbacks.hasTenantScope && (callbacks.activeBudgetIsDraft ?? true),
              title:
                callbacks.activeBudgetIsDraft === false
                  ? 'Solo disponible en versiones BORRADOR'
                  : 'Seleccionar rubros, subrubros e ítems desde los 5 catálogos preestablecidos',
              onClick: callbacks.onOpenCatalogPicker,
            },
            {
              id: 'budget-new-chapter',
              label: 'Nuevo rubro',
              icon: 'plus',
              enabled: callbacks.hasTenantScope && (callbacks.activeBudgetIsDraft ?? true),
              onClick: callbacks.onNewBudgetChapter,
            },
            {
              id: 'budget-recalc',
              label: 'Recalcular',
              icon: 'refresh',
              enabled: true,
              onClick: callbacks.onRefreshBudgetTree,
            },
          ],
        },
        {
          id: 'indirect-group',
          label: 'Indirectos y Honorarios',
          commands: [
            {
              id: 'indirect-costs',
              label: 'Indirectos y Honorarios',
              icon: 'calculator',
              enabled: callbacks.hasTenantScope,
              onClick: callbacks.onOpenIndirectsAndFees,
            },
          ],
        },
        {
          id: 'view-mode-group',
          label: 'Previsualización',
          commands: [
            {
              id: 'view-professional',
              label: 'Vista Profesional',
              icon: 'apu',
              enabled: true,
              active: callbacks.budgetViewMode === 'PROFESSIONAL',
              onClick: () => callbacks.onSelectViewMode('PROFESSIONAL'),
            },
            {
              id: 'view-client',
              label: 'Vista Cliente',
              icon: 'project',
              enabled: true,
              active: callbacks.budgetViewMode === 'CLIENT',
              onClick: () => callbacks.onSelectViewMode('CLIENT'),
            },
          ],
        },
      ],
    },
    {
      id: 'catalog',
      label: WORKSPACE_TAB_REGISTRY.catalog.label,
      groups: [
        {
          id: 'catalog-views',
          label: 'Biblioteca',
          commands: [
            {
              id: 'presets-library',
              label: 'Presets obra',
              icon: 'preset',
              enabled: true,
              onClick: callbacks.onShowCatalogPresets,
            },
            {
              id: 'master-library',
              label: 'Insumos maestros',
              icon: 'catalog',
              enabled: true,
              onClick: callbacks.onShowCatalogResources,
            },
          ],
        },
        {
          id: 'procurement-views',
          label: 'Explosión y Compras',
          commands: [
            {
              id: 'resource-explosion',
              label: 'Explosión insumos',
              icon: 'apu',
              enabled: callbacks.hasTenantScope,
              onClick: callbacks.onShowResourceExplosion,
            },
            {
              id: 'suppliers-panel',
              label: 'Proveedores',
              icon: 'studio',
              enabled: callbacks.hasTenantScope,
              onClick: callbacks.onShowSuppliers,
            },
          ],
        },
        {
          id: 'catalog-ops',
          label: 'Gestión e Intercambio',
          commands: [
            {
              id: 'new-resource',
              label: 'Nuevo insumo',
              icon: 'plus',
              enabled: true,
              onClick: callbacks.onNewCatalogResource,
            },
            {
              id: 'import-export',
              label: 'JSON / SQL',
              icon: 'exportXls',
              enabled: true,
              onClick: callbacks.onOpenCatalogImportExport,
            },
          ],
        },
      ],
    },
    {
      id: 'costs',
      label: WORKSPACE_TAB_REGISTRY.costs.label,
      groups: [
        {
          id: 'currency-group',
          label: 'Bimonetario',
          commands: [
            {
              id: 'fx-rates',
              label: 'Tipo de cambio',
              icon: 'currency',
              enabled: true,
              onClick: callbacks.onOpenExchangeRates,
            },
            {
              id: 'ipc-icc',
              label: 'Índices IPC/ICC',
              icon: 'index',
              enabled: true,
              onClick: callbacks.onOpenPriceIndices,
            },
          ],
        },
        {
          id: 'indexation-group',
          label: 'Indirectos, Honorarios e Intercambio',
          commands: [
            {
              id: 'costs-indirects-fees',
              label: 'Costos Indirectos y Honorarios',
              icon: 'calculator',
              enabled: callbacks.hasTenantScope,
              onClick: callbacks.onOpenIndirectsAndFees,
            },
            {
              id: 'indexation-wizard',
              label: 'Reexpresar obra',
              icon: 'refresh',
              enabled: callbacks.hasTenantScope,
              onClick: callbacks.onOpenIndexationWizard,
            },
            {
              id: 'economics-transfer',
              label: 'JSON / SQL',
              icon: 'exportXls',
              enabled: true,
              onClick: callbacks.onOpenEconomicsTransfer,
            },
          ],
        },
      ],
    },
    {
      id: 'certificates',
      label: WORKSPACE_TAB_REGISTRY.certificates.label,
      groups: [
        {
          id: 'cert-group',
          label: 'Certificación',
          commands: [
            {
              id: 'new-cert',
              label: 'Nuevo certificado',
              icon: 'certificate',
              enabled: callbacks.hasTenantScope,
              onClick: callbacks.onNewCertificate,
            },
          ],
        },
      ],
    },
    {
      id: 'planning',
      label: WORKSPACE_TAB_REGISTRY.planning.label,
      groups: [
        {
          id: 'planning-group',
          label: 'Programación',
          commands: [
            {
              id: 'gantt-schedule',
              label: 'Cronograma Gantt',
              icon: 'gantt',
              enabled: callbacks.hasTenantScope,
              active: callbacks.planningSubView === 'gantt' || !callbacks.planningSubView,
              onClick: callbacks.onShowGantt,
            },
            {
              id: 'workforce-histogram',
              label: 'Histograma MO',
              icon: 'histogram',
              enabled: callbacks.hasTenantScope,
              active: callbacks.planningSubView === 'histogram',
              onClick: callbacks.onShowWorkforceHistogram ?? callbacks.onShowGantt,
            },
            {
              id: 'investment-curve',
              label: 'Curva de inversión',
              icon: 'curve',
              enabled: callbacks.hasTenantScope,
              active: callbacks.planningSubView === 'curve',
              onClick: callbacks.onShowInvestmentCurve,
            },
          ],
        },
        {
          id: 'planning-ops',
          label: 'Tareas',
          commands: [
            {
              id: 'new-schedule-task',
              label: 'Nueva tarea',
              icon: 'plus',
              enabled: callbacks.hasTenantScope,
              onClick: callbacks.onNewScheduleTask,
            },
            {
              id: 'autogenerate-gantt',
              label: 'Autogenerar Gantt',
              icon: 'refresh',
              enabled: callbacks.hasTenantScope,
              onClick: callbacks.onAutoGenerateGantt,
            },
          ],
        },
      ],
    },
    {
      id: 'export',
      label: WORKSPACE_TAB_REGISTRY.export.label,
      groups: [
        {
          id: 'export-pdf-group',
          label: 'Entregables PDF',
          commands: [
            {
              id: 'export-pdf-client',
              label: 'PDF Cliente',
              icon: 'exportPdf',
              enabled: callbacks.hasTenantScope,
              onClick: callbacks.onExportPdfClient,
            },
            {
              id: 'export-pdf-professional',
              label: 'PDF Profesional',
              icon: 'exportPdf',
              enabled: callbacks.hasTenantScope,
              onClick: callbacks.onExportPdfProfessional,
            },
            {
              id: 'export-pdf-triplicate',
              label: 'Cert. Triplicado',
              icon: 'certificate',
              enabled: callbacks.hasTenantScope,
              onClick: callbacks.onOpenExportPanel,
            },
          ],
        },
        {
          id: 'export-xls-group',
          label: 'Planilla de Cálculo',
          commands: [
            {
              id: 'export-xlsx',
              label: 'Exportar Excel',
              icon: 'exportXls',
              enabled: callbacks.hasTenantScope,
              onClick: callbacks.onExportExcel,
            },
          ],
        },
      ],
    },
  ];
}
