import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { useState } from 'react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import * as planningService from '../../services/planningService';
import * as projectService from '../../services/projectService';
import type { GanttChart, InvestmentCurve, PlanningSubView } from '../../types/planning';
import type { ProjectDetail, ProjectSummary } from '../../types/projects';
import { PlanningModule } from './PlanningModule';

vi.mock('../../services/projectService');
vi.mock('../../services/planningService');

const mockProjectSummary: ProjectSummary = {
  id: 'prj-1',
  code: 'PRY-2026-001',
  name: 'Residencia Belgrano',
  location: 'CABA',
  clientName: 'Comitente S.A.',
  coveredAreaM2: 250,
  semiCoveredAreaM2: 35,
  activeVersionId: 'ver-1',
  activeVersionCode: 'v1',
  activeVersionType: 'BASE',
  activeVersionStatus: 'BORRADOR',
  baseCurrencyCode: 'ARS',
  secondaryCurrencyCode: 'USD',
  directTotal: 300000,
  versionCount: 1,
  createdAtUtc: '2026-12-01T00:00:00Z',
};

const mockProjectDetail: ProjectDetail = {
  id: 'prj-1',
  code: 'PRY-2026-001',
  name: 'Residencia Belgrano',
  location: 'CABA',
  coveredAreaM2: 250,
  semiCoveredAreaM2: 35,
  clientName: 'Comitente S.A.',
  clientTaxId: '30-70000000-1',
  clientAddress: 'Av. Cabildo 1200',
  clientContact: 'contacto@comitente.ar',
  executionTermDays: 180,
  offerValidityDays: 30,
  paymentTerms: 'Certificación mensual',
  exclusions: '',
  technicalNotes: '',
  createdAtUtc: '2026-12-01T00:00:00Z',
  selectedVersion: {
    id: 'ver-1',
    projectId: 'prj-1',
    versionNumber: 1,
    versionCode: 'v1',
    type: 'BASE',
    status: 'BORRADOR',
    baseVersionId: null,
    issuedAtUtc: null,
    baseCurrencyCode: 'ARS',
    secondaryCurrencyCode: 'USD',
    frozenHashSha256: null,
    directTotal: 300000,
    createdAtUtc: '2026-12-01T00:00:00Z',
    chapters: [],
  },
  versions: [
    {
      id: 'ver-1',
      versionNumber: 1,
      versionCode: 'v1',
      type: 'BASE',
      status: 'BORRADOR',
      baseVersionId: null,
      issuedAtUtc: null,
      baseCurrencyCode: 'ARS',
      secondaryCurrencyCode: 'USD',
      frozenHashSha256: null,
      directTotal: 300000,
      createdAtUtc: '2026-12-01T00:00:00Z',
    },
  ],
};

function buildMockGantt(includeSaturdays = false): GanttChart {
  return {
    projectId: 'prj-1',
    budgetVersionId: 'ver-1',
    versionCode: 'v1',
    baseCurrencyCode: 'ARS',
    secondaryCurrencyCode: 'USD',
    budgetDirectTotalPrimary: 300000,
    scheduledTotalPrimary: 300000,
    projectStartDate: '2027-01-04',
    projectEndDate: includeSaturdays ? '2027-02-05' : '2027-02-12',
    totalDurationDays: includeSaturdays ? 33 : 40,
    workdayHours: 8,
    includeSaturdays,
    holidays: [
      {
        id: 'hol-1',
        projectId: 'prj-1',
        holidayDate: '2027-01-13',
        description: 'Feriado Local',
      },
    ],
    totalWorkingDays: 22,
    totalCalendarDays: includeSaturdays ? 33 : 40,
    totalRoundingSlackDays: 1.45,
    criticalTaskCount: 2,
    peakOfficials: 4,
    peakHelpers: 3,
    criticalPathTaskCodes: ['T02', 'T04'],
    dailyWorkforceHistogram: [
      {
        date: '2027-01-04',
        totalOfficials: 4,
        totalHelpers: 3,
        totalWorkers: 7,
        byTrade: [
          { laborTrade: 'ALBANILERIA', officials: 3, helpers: 3, totalWorkers: 6 },
          { laborTrade: 'ELECTRICIDAD', officials: 1, helpers: 0, totalWorkers: 1 },
        ],
      },
      {
        date: '2027-01-05',
        totalOfficials: 2,
        totalHelpers: 2,
        totalWorkers: 4,
        byTrade: [{ laborTrade: 'ALBANILERIA', officials: 2, helpers: 2, totalWorkers: 4 }],
      },
    ],
    tasks: [
      {
        id: 'sum-1',
        taskCode: 'T01',
        name: 'R01 — Estructura',
        startDate: '2027-01-04',
        endDate: '2027-01-18',
        durationDays: 15,
        manualProgressPercent: 0,
        certifiedProgressPercent: 50,
        effectiveProgressPercent: 50,
        projectChapterId: 'ch-1',
        projectSubChapterId: null,
        projectItemId: null,
        linkedBudgetLevel: 'CHAPTER',
        linkedBudgetCode: 'R01',
        linkedBudgetName: 'Estructura',
        linkedBudgetAmountPrimary: 200000,
        linkedBudgetAmountSecondary: 200,
        predecessorTaskId: null,
        predecessorTaskCode: null,
        sortOrder: 1,
        taskLevel: 'CHAPTER_SUMMARY',
        parentSummaryTaskId: null,
        assignedOfficials: 0,
        assignedHelpers: 0,
        rawDurationDays: 8.59,
        scheduledDurationDays: 9,
        roundingRemainderDays: 0.41,
        totalFloatDays: 0,
        freeFloatDays: 0,
        isCritical: true,
        dependencies: [],
      },
      {
        id: 'item-1',
        taskCode: 'T02',
        name: 'R01.01.001 — Losa H°A°',
        startDate: '2027-01-04',
        endDate: '2027-01-18',
        durationDays: 15,
        manualProgressPercent: 0,
        certifiedProgressPercent: 50,
        effectiveProgressPercent: 50,
        projectChapterId: null,
        projectSubChapterId: null,
        projectItemId: 'it-1',
        linkedBudgetLevel: 'ITEM',
        linkedBudgetCode: 'R01.01.001',
        linkedBudgetName: 'Losa H°A°',
        linkedBudgetAmountPrimary: 200000,
        linkedBudgetAmountSecondary: 200,
        predecessorTaskId: null,
        predecessorTaskCode: null,
        sortOrder: 2,
        taskLevel: 'ITEM',
        parentSummaryTaskId: 'sum-1',
        assignedOfficials: 2,
        assignedHelpers: 2,
        rawDurationDays: 8.59,
        scheduledDurationDays: 9,
        roundingRemainderDays: 0.41,
        totalFloatDays: 0,
        freeFloatDays: 0,
        isCritical: true,
        laborTrade: 'HORMIGON_ARMADO',
        defaultOfficials: 2,
        defaultHelpers: 2,
        recommendedMaxCrews: 3,
        officialHoursPerUnit: 1.5,
        helperHoursPerUnit: 1.5,
        laborConditioningFactor: 1.0,
        itemQuantity: 92,
        itemUnit: 'm2',
        dependencies: [],
      },
      {
        id: 'sum-2',
        taskCode: 'T03',
        name: 'R02 — Terminaciones',
        startDate: '2027-01-28',
        endDate: includeSaturdays ? '2027-02-05' : '2027-02-12',
        durationDays: includeSaturdays ? 9 : 16,
        manualProgressPercent: 0,
        certifiedProgressPercent: 0,
        effectiveProgressPercent: 0,
        projectChapterId: 'ch-2',
        projectSubChapterId: null,
        projectItemId: null,
        linkedBudgetLevel: 'CHAPTER',
        linkedBudgetCode: 'R02',
        linkedBudgetName: 'Terminaciones',
        linkedBudgetAmountPrimary: 100000,
        linkedBudgetAmountSecondary: 100,
        predecessorTaskId: 'sum-1',
        predecessorTaskCode: 'T01',
        sortOrder: 3,
        taskLevel: 'CHAPTER_SUMMARY',
        parentSummaryTaskId: null,
        assignedOfficials: 0,
        assignedHelpers: 0,
        rawDurationDays: 5.96,
        scheduledDurationDays: 7,
        roundingRemainderDays: 1.04,
        totalFloatDays: 0,
        freeFloatDays: 0,
        isCritical: true,
        dependencies: [
          {
            id: 'dep-1',
            taskId: 'sum-2',
            predecessorTaskId: 'sum-1',
            predecessorTaskCode: 'T01',
            dependencyType: 'FS',
            lagDays: 7,
            isFromTemplate: true,
            isManualOverride: false,
          },
        ],
      },
      {
        id: 'item-2',
        taskCode: 'T04',
        name: 'R02.01.001 — Pintura Interior',
        startDate: '2027-01-28',
        endDate: includeSaturdays ? '2027-02-05' : '2027-02-12',
        durationDays: includeSaturdays ? 9 : 16,
        manualProgressPercent: 0,
        certifiedProgressPercent: 0,
        effectiveProgressPercent: 0,
        projectChapterId: null,
        projectSubChapterId: null,
        projectItemId: 'it-2',
        linkedBudgetLevel: 'ITEM',
        linkedBudgetCode: 'R02.01.001',
        linkedBudgetName: 'Pintura Interior',
        linkedBudgetAmountPrimary: 100000,
        linkedBudgetAmountSecondary: 100,
        predecessorTaskId: 'item-1',
        predecessorTaskCode: 'T02',
        sortOrder: 4,
        taskLevel: 'ITEM',
        parentSummaryTaskId: 'sum-2',
        assignedOfficials: 1,
        assignedHelpers: 1,
        rawDurationDays: 5.96,
        scheduledDurationDays: 7,
        roundingRemainderDays: 1.04,
        totalFloatDays: 0,
        freeFloatDays: 0,
        isCritical: true,
        laborTrade: 'PINTURA',
        defaultOfficials: 1,
        defaultHelpers: 1,
        recommendedMaxCrews: 2,
        dependencies: [
          {
            id: 'dep-2',
            taskId: 'item-2',
            predecessorTaskId: 'item-1',
            predecessorTaskCode: 'T02',
            dependencyType: 'FS',
            lagDays: 7,
            isFromTemplate: true,
            isManualOverride: false,
          },
        ],
      },
    ],
    budgetLinks: [
      {
        level: 'CHAPTER',
        entityId: 'ch-1',
        code: 'R01',
        name: 'Estructura',
        directAmountPrimary: 200000,
        directAmountSecondary: 200,
      },
      {
        level: 'CHAPTER',
        entityId: 'ch-2',
        code: 'R02',
        name: 'Terminaciones',
        directAmountPrimary: 100000,
        directAmountSecondary: 100,
      },
    ],
  };
}

function makeCurve(indexType: 'NONE' | 'IPC' | 'ICC'): InvestmentCurve {
  const factor2 = indexType === 'ICC' ? 1.1 : 1;
  return {
    projectId: 'prj-1',
    budgetVersionId: 'ver-1',
    versionCode: 'v1',
    currencyMode: 'BASE',
    currencyCode: 'ARS',
    indexType,
    baseIndexPeriodCode: indexType === 'NONE' ? null : '2027-01',
    appliedExchangeRateValue: 1000,
    appliedExchangeRateDate: '2026-12-01',
    budgetDirectTotal: 300000,
    scheduledPlannedTotal: 300000,
    unscheduledBudgetAmount: 0,
    plannedAdjustedTotal: 200000 + 100000 * factor2,
    certifiedTotal: 100000,
    actualPaidTotal: 80000,
    points: [
      {
        periodCode: '2027-01',
        year: 2027,
        month: 1,
        indexFactorApplied: 1,
        plannedMonthly: 200000,
        plannedCumulative: 200000,
        plannedAdjustedMonthly: 200000,
        plannedAdjustedCumulative: 200000,
        certifiedMonthly: 100000,
        certifiedCumulative: 100000,
        actualPaidMonthly: 80000,
        actualPaidCumulative: 80000,
        certifiedVsPlannedVariance: -100000,
        actualVsPlannedVariance: -120000,
        actualVsCertifiedVariance: -20000,
      },
      {
        periodCode: '2027-02',
        year: 2027,
        month: 2,
        indexFactorApplied: factor2,
        plannedMonthly: 100000,
        plannedCumulative: 300000,
        plannedAdjustedMonthly: 100000 * factor2,
        plannedAdjustedCumulative: 200000 + 100000 * factor2,
        certifiedMonthly: 0,
        certifiedCumulative: 100000,
        actualPaidMonthly: 0,
        actualPaidCumulative: 80000,
        certifiedVsPlannedVariance: -200000,
        actualVsPlannedVariance: -220000,
        actualVsCertifiedVariance: -20000,
      },
    ],
  };
}

function PlanningHarness() {
  const [subView, setSubView] = useState<PlanningSubView>('gantt');
  const [newTaskNonce, setNewTaskNonce] = useState(0);
  return (
    <>
      <TechnicalButton variant="secondary" onClick={() => setNewTaskNonce((n) => n + 1)}>
        Ribbon: Nueva Tarea
      </TechnicalButton>
      <PlanningModule
        initialProjectId="prj-1"
        initialVersionId="ver-1"
        activeSubView={subView}
        onSubViewChange={setSubView}
        openNewTaskNonce={newTaskNonce}
        openAutoGenerateNonce={0}
        onNotify={() => undefined}
      />
    </>
  );
}

describe('PlanningModule', () => {
  beforeEach(() => {
    vi.resetAllMocks();
    vi.mocked(projectService.fetchProjects).mockResolvedValue([mockProjectSummary]);
    vi.mocked(projectService.fetchProjectDetail).mockResolvedValue(mockProjectDetail);
    vi.mocked(planningService.getGantt).mockResolvedValue(buildMockGantt(false));
    vi.mocked(planningService.updateWorkCalendar).mockImplementation(async (_p, _v, req) =>
      buildMockGantt(req.includeSaturdays),
    );
    vi.mocked(planningService.getInvestmentCurve).mockImplementation(async (_p, _v, _c, idx) =>
      makeCurve(idx),
    );
    vi.mocked(planningService.createScheduleTask).mockResolvedValue({
      ...buildMockGantt(false).tasks[0],
      id: 'task-5',
      taskCode: 'T05',
      name: 'Hito Entrega Final',
    });
  });

  it('alterna Vista por Rubros ↔ Desglose por Ítems, expande un rubro individual, conmuta Lun–Vie ↔ Lun–Sáb y muestra Ruta Crítica e Histograma MO', async () => {
    render(<PlanningHarness />);

    await waitFor(() => {
      expect(screen.getByTestId('gantt-svg')).toBeInTheDocument();
    });

    // KPIs globales visibles
    expect(screen.getByText('22 días háb.')).toBeInTheDocument();
    expect(screen.getByText('1,45 días')).toBeInTheDocument();
    expect(screen.getByText('2 tareas')).toBeInTheDocument();
    expect(screen.getByText('4 Of · 3 Ay')).toBeInTheDocument();

    // En Vista por Rubros (por defecto), se ven rubros T01 y T03 pero NO sus hijos T02/T04
    expect(screen.getByTestId('gantt-bar-T01')).toBeInTheDocument();
    expect(screen.getByTestId('gantt-bar-T03')).toBeInTheDocument();
    expect(screen.queryByTestId('gantt-bar-T02')).not.toBeInTheDocument();
    expect(screen.queryByTestId('gantt-bar-T04')).not.toBeInTheDocument();

    // Expandir rubro individual R01 — Estructura
    fireEvent.click(screen.getByRole('button', { name: 'Expandir R01 — Estructura' }));
    expect(screen.getByTestId('gantt-bar-T02')).toBeInTheDocument();
    expect(screen.getByTestId('gantt-bar-T02')).toHaveAttribute('data-critical', 'true');
    expect(screen.queryByTestId('gantt-bar-T04')).not.toBeInTheDocument();

    // Alternar a Desglose por Ítems -> revela también T04 y etiquetas +7d y [CRÍTICA]
    fireEvent.click(screen.getByRole('button', { name: 'Desglose por Ítems' }));
    expect(screen.getByTestId('gantt-bar-T04')).toBeInTheDocument();
    expect(screen.getAllByText('CRÍTICA').length).toBeGreaterThan(0);
    expect(screen.getAllByText('+7d').length).toBeGreaterThan(0);

    // Conmutar Lun–Vie (8h) -> Lun–Sáb (8h)
    fireEvent.click(screen.getByRole('button', { name: 'Lun–Sáb (8h)' }));
    await waitFor(() => {
      expect(planningService.updateWorkCalendar).toHaveBeenCalledWith(
        'prj-1',
        'ver-1',
        expect.objectContaining({ includeSaturdays: true }),
      );
    });
    expect(screen.getByText('LUN–SÁB · 8H')).toBeInTheDocument();

    // Abrir sub-vista Histograma MO
    fireEvent.click(screen.getByRole('tab', { name: 'Histograma MO' }));
    await waitFor(() => {
      expect(screen.getByTestId('workforce-histogram-svg')).toBeInTheDocument();
    });
    expect(screen.getByText('ALBANILERIA')).toBeInTheDocument();
    expect(screen.getByText('ELECTRICIDAD')).toBeInTheDocument();
    expect(screen.getByText('7 operarios')).toBeInTheDocument();
  });

  it('permite crear tarea por modal y cambiar índice en Curva de Inversión', async () => {
    render(<PlanningHarness />);

    await waitFor(() => {
      expect(screen.getByTestId('gantt-svg')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByRole('button', { name: 'Ribbon: Nueva Tarea' }));
    expect(screen.getByText('Nueva Tarea del Cronograma')).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText('Nombre de la tarea'), {
      target: { value: 'Hito Entrega Final' },
    });
    fireEvent.change(screen.getByLabelText('Fecha de inicio'), {
      target: { value: '2027-03-04' },
    });
    fireEvent.change(screen.getByLabelText('Fecha de fin'), {
      target: { value: '2027-03-10' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Crear tarea' }));

    await waitFor(() => {
      expect(planningService.createScheduleTask).toHaveBeenCalledWith(
        'prj-1',
        'ver-1',
        expect.objectContaining({
          name: 'Hito Entrega Final',
          startDate: '2027-03-04',
          endDate: '2027-03-10',
        }),
      );
    });

    fireEvent.click(screen.getByRole('tab', { name: 'Curva de Inversión (S)' }));

    await waitFor(() => {
      expect(screen.getByTestId('investment-curve-svg')).toBeInTheDocument();
    });

    fireEvent.change(screen.getByLabelText('Índice de reexpresión'), {
      target: { value: 'ICC' },
    });

    await waitFor(() => {
      expect(planningService.getInvestmentCurve).toHaveBeenCalledWith(
        'prj-1',
        'ver-1',
        'BASE',
        'ICC',
        null,
      );
    });
    expect(screen.getByText('Curva de Inversión S · ARS · Índice ICC')).toBeInTheDocument();
  });
});
