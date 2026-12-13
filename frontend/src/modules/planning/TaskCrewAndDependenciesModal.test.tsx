import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import type { ScheduleTask } from '../../types/planning';
import { TaskCrewAndDependenciesModal } from './TaskCrewAndDependenciesModal';

const taskA: ScheduleTask = {
  id: 'task-a',
  taskCode: 'T01',
  name: 'R01.01.001 — Excavación',
  startDate: '2027-01-04',
  endDate: '2027-01-06',
  durationDays: 3,
  manualProgressPercent: 0,
  certifiedProgressPercent: 0,
  effectiveProgressPercent: 0,
  projectChapterId: null,
  projectSubChapterId: null,
  projectItemId: 'it-1',
  linkedBudgetLevel: 'ITEM',
  linkedBudgetCode: 'R01.01.001',
  linkedBudgetName: 'Excavación',
  linkedBudgetAmountPrimary: 100000,
  linkedBudgetAmountSecondary: 100,
  predecessorTaskId: null,
  predecessorTaskCode: null,
  sortOrder: 1,
  taskLevel: 'ITEM',
  assignedOfficials: 1,
  assignedHelpers: 1,
  rawDurationDays: 2.5,
  scheduledDurationDays: 3,
  roundingRemainderDays: 0.5,
  isCritical: true,
  defaultOfficials: 1,
  defaultHelpers: 1,
  recommendedMaxCrews: 2,
  officialHoursPerUnit: 1.0,
  helperHoursPerUnit: 1.0,
  laborConditioningFactor: 1.0,
  productivitySourceReference: 'Chandías / CAPSF',
  itemQuantity: 20,
  itemUnit: 'm2',
  dependencies: [],
};

const taskB: ScheduleTask = {
  ...taskA,
  id: 'task-b',
  taskCode: 'T02',
  name: 'R03.01.001 — Hormigón Armado',
  projectItemId: 'it-2',
  sortOrder: 2,
  dependencies: [
    {
      id: 'dep-cat-1',
      taskId: 'task-b',
      predecessorTaskId: 'task-a',
      predecessorTaskCode: 'T01',
      dependencyType: 'FS',
      lagDays: 0,
      isFromTemplate: true,
      isManualOverride: false,
    },
  ],
};

const taskC: ScheduleTask = {
  ...taskA,
  id: 'task-c',
  taskCode: 'T03',
  name: 'R05.01.001 — Mampostería',
  projectItemId: 'it-3',
  sortOrder: 3,
  dependencies: [],
};

describe('TaskCrewAndDependenciesModal', () => {
  it('muestra duración redondeada, remanente de holgura, alerta de desbalance/saturación e impacto APU al editar cuadrilla', async () => {
    const onUpdateCrew = vi.fn().mockResolvedValue(undefined);

    render(
      <TaskCrewAndDependenciesModal
        existingTasks={[taskA, taskB, taskC]}
        budgetLinks={[]}
        editingTask={taskB}
        workdayHours={8}
        baseCurrencyCode="ARS"
        versionIsMutable={true}
        lastLaborCostDeltaBase={288000}
        busy={false}
        error={null}
        onClose={() => undefined}
        onCreate={vi.fn().mockResolvedValue(undefined)}
        onUpdate={vi.fn().mockResolvedValue(undefined)}
        onUpdateCrew={onUpdateCrew}
        onUpdateDependencies={vi.fn().mockResolvedValue(undefined)}
      />,
    );

    // Verifica rendimiento normalizado, fuente técnica y preview inicial (20 m2 * 1h / 8h = 2,50 d -> 3 d, +0,50 d)
    expect(screen.getByText(/Chandías \/ CAPSF/)).toBeInTheDocument();
    expect(screen.getByText('2,50 d')).toBeInTheDocument();
    expect(screen.getByText('3 d')).toBeInTheDocument();
    expect(screen.getByText('+0,50 d')).toBeInTheDocument();
    expect(screen.getByTestId('crew-apu-delta')).toHaveTextContent('+ARS 288.000,00');

    // Cambiar a cuadrilla desbalanceada y saturada: 1 Of + 3 Ay (recommendedMaxCrews = 2 -> 3 > 1*2)
    fireEvent.change(screen.getByLabelText('Ayudantes asignados'), { target: { value: '3' } });

    expect(screen.getByText('DESBALANCE CUADRILLA')).toBeInTheDocument();
    expect(screen.getByText('SATURACIÓN FRENTE')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Aplicar cuadrilla y recalcular' }));
    await waitFor(() => {
      expect(onUpdateCrew).toHaveBeenCalledWith('task-b', {
        assignedOfficials: 1,
        assignedHelpers: 3,
        isManualDateOverride: false,
      });
    });

    // Botón Aplicar recomendada restaura 1 Of + 1 Ay
    fireEvent.click(screen.getByRole('button', { name: 'Aplicar recomendada' }));
    expect(screen.getByLabelText('Ayudantes asignados')).toHaveValue('1');
  });

  it('permite editar múltiples predecesoras (FS/SS + LagDays) marcando override manual y muestra errores de ciclo', async () => {
    const onUpdateDependencies = vi.fn().mockResolvedValue(undefined);

    render(
      <TaskCrewAndDependenciesModal
        existingTasks={[taskA, taskB, taskC]}
        budgetLinks={[]}
        editingTask={taskB}
        workdayHours={8}
        baseCurrencyCode="ARS"
        versionIsMutable={true}
        lastLaborCostDeltaBase={0}
        busy={false}
        error="Dependencia circular detectada en el cronograma: T02 -> T03 -> T02."
        onClose={() => undefined}
        onCreate={vi.fn().mockResolvedValue(undefined)}
        onUpdate={vi.fn().mockResolvedValue(undefined)}
        onUpdateCrew={vi.fn().mockResolvedValue(undefined)}
        onUpdateDependencies={onUpdateDependencies}
      />,
    );

    // Error de ciclo visible en alerta accesible
    expect(screen.getByRole('alert')).toHaveTextContent('T02 -> T03 -> T02');

    // Cambiar a Pestaña 2: Precedencias Constructivas
    fireEvent.click(screen.getByRole('tab', { name: 'Precedencias Constructivas' }));

    // Muestra dependencia de catálogo existente T01
    expect(screen.getByText('CATÁLOGO')).toBeInTheDocument();

    // Agregar segunda predecesora T03 con SS + 7 días de espera
    fireEvent.change(screen.getByLabelText('Tarea predecesora'), { target: { value: 'task-c' } });
    fireEvent.change(screen.getByLabelText('Tipo de vínculo'), { target: { value: 'SS' } });
    fireEvent.change(screen.getByLabelText('Espera técnica (días)'), { target: { value: '7' } });
    fireEvent.click(screen.getByRole('button', { name: 'Agregar' }));

    expect(screen.getByText('MANUAL')).toBeInTheDocument();
    expect(screen.getByText('+7 d')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Guardar precedencias' }));
    await waitFor(() => {
      expect(onUpdateDependencies).toHaveBeenCalledWith('task-b', {
        dependencies: [
          {
            predecessorTaskId: 'task-a',
            dependencyType: 'FS',
            lagDays: 0,
            isFromTemplate: false,
            isManualOverride: true,
          },
          {
            predecessorTaskId: 'task-c',
            dependencyType: 'SS',
            lagDays: 7,
            isFromTemplate: false,
            isManualOverride: true,
          },
        ],
      });
    });
  });
});
