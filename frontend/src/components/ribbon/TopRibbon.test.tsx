import { fireEvent, render, screen } from '@testing-library/react';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import {
  buildWorkspaceRibbonTabs,
  type WorkspaceTabId,
} from '../../modules/workspace/workspaceCapabilities';
import { TopRibbon } from './TopRibbon';

function RibbonHarness({
  showAdminButton,
  onAdminClick,
  onNewProject,
}: {
  showAdminButton: boolean;
  onAdminClick?: () => void;
  onNewProject?: () => void;
}) {
  const [activeTab, setActiveTab] = useState<WorkspaceTabId>('projects');
  const tabs = buildWorkspaceRibbonTabs({
    hasTenantScope: true,
    budgetViewMode: 'PROFESSIONAL',
    onSelectProjects: () => setActiveTab('projects'),
    onNewProject: onNewProject ?? (() => undefined),
    onOpenStudioProfile: () => undefined,
    onRequestLogout: () => undefined,
    onShowBudgetTree: () => setActiveTab('budget'),
    onShowBudgetVariance: () => setActiveTab('budget'),
    onOpenCatalogPicker: () => undefined,
    onNewBudgetChapter: () => undefined,
    onRefreshBudgetTree: () => undefined,
    onOpenIndirectsAndFees: () => undefined,
    onSelectViewMode: () => undefined,
    onShowCatalogPresets: () => setActiveTab('catalog'),
    onShowCatalogResources: () => setActiveTab('catalog'),
    onShowResourceExplosion: () => setActiveTab('catalog'),
    onShowSuppliers: () => setActiveTab('catalog'),
    onNewCatalogResource: () => undefined,
    onOpenCatalogImportExport: () => undefined,
    onOpenExchangeRates: () => setActiveTab('costs'),
    onOpenPriceIndices: () => setActiveTab('costs'),
    onOpenIndexationWizard: () => setActiveTab('costs'),
    onOpenEconomicsTransfer: () => setActiveTab('costs'),
    onNewCertificate: () => setActiveTab('certificates'),
    onShowGantt: () => setActiveTab('planning'),
    onShowInvestmentCurve: () => setActiveTab('planning'),
    onNewScheduleTask: () => setActiveTab('planning'),
    onAutoGenerateGantt: () => setActiveTab('planning'),
    onExportPdfClient: () => setActiveTab('export'),
    onExportPdfProfessional: () => setActiveTab('export'),
    onExportExcel: () => setActiveTab('export'),
    onOpenExportPanel: () => setActiveTab('export'),
  });

  return (
    <TopRibbon
      brandTitle="ArchiPlan · Test"
      userMeta="EST-001 · test@archiplan.local"
      tabs={tabs}
      activeTabId={activeTab}
      onSelectTab={(id) => setActiveTab(id as WorkspaceTabId)}
      showAdminButton={showAdminButton}
      onAdminClick={onAdminClick}
    />
  );
}

describe('TopRibbon', () => {
  it('renderiza las 7 pestañas técnicas y actualiza comandos al cambiar de pestaña', () => {
    const onNewProject = vi.fn();
    render(<RibbonHarness showAdminButton={false} onNewProject={onNewProject} />);

    const expectedTabs = [
      'INICIO / PROYECTOS',
      'PRESUPUESTO Y APU',
      'CATÁLOGO Y PROVEEDORES',
      'COSTOS E ÍNDICES',
      'CERTIFICADOS',
      'PLANIFICACIÓN Y CURVAS',
      'EXPORTACIÓN',
    ];

    for (const label of expectedTabs) {
      expect(screen.getByRole('tab', { name: label })).toBeInTheDocument();
    }

    expect(screen.getByRole('tab', { name: 'INICIO / PROYECTOS' })).toHaveAttribute(
      'aria-selected',
      'true',
    );

    fireEvent.click(screen.getByRole('button', { name: 'Nuevo proyecto' }));
    expect(onNewProject).toHaveBeenCalledTimes(1);

    fireEvent.click(screen.getByRole('tab', { name: 'PRESUPUESTO Y APU' }));
    expect(screen.getByRole('button', { name: 'Agregar desde catálogo' })).toBeEnabled();

    fireEvent.click(screen.getByRole('tab', { name: 'COSTOS E ÍNDICES' }));
    expect(screen.getByRole('tab', { name: 'COSTOS E ÍNDICES' })).toHaveAttribute(
      'aria-selected',
      'true',
    );
    expect(screen.getByRole('button', { name: 'Índices IPC/ICC' })).toBeEnabled();

    fireEvent.click(screen.getByRole('tab', { name: 'CERTIFICADOS' }));
    expect(screen.getByRole('button', { name: 'Nuevo certificado' })).toBeEnabled();

    fireEvent.click(screen.getByRole('tab', { name: 'PLANIFICACIÓN Y CURVAS' }));
    expect(screen.getByRole('button', { name: 'Cronograma Gantt' })).toBeEnabled();
    expect(screen.getByRole('button', { name: 'Curva de inversión' })).toBeEnabled();

    fireEvent.click(screen.getByRole('tab', { name: 'EXPORTACIÓN' }));
    expect(screen.getByRole('button', { name: 'PDF Cliente' })).toBeEnabled();
    expect(screen.getByRole('button', { name: 'PDF Profesional' })).toBeEnabled();
    expect(screen.getByRole('button', { name: 'Exportar Excel' })).toBeEnabled();
  });

  it('muestra el botón ADMIN únicamente cuando el rol tiene permiso de administrador', () => {
    const onAdminClick = vi.fn();
    const { rerender } = render(
      <RibbonHarness showAdminButton={false} onAdminClick={onAdminClick} />,
    );

    expect(screen.queryByRole('button', { name: 'ADMIN' })).not.toBeInTheDocument();

    rerender(<RibbonHarness showAdminButton onAdminClick={onAdminClick} />);
    const adminButton = screen.getByRole('button', { name: 'ADMIN' });
    expect(adminButton).toBeInTheDocument();

    fireEvent.click(adminButton);
    expect(onAdminClick).toHaveBeenCalledTimes(1);
  });
});
