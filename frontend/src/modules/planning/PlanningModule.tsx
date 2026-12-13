import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { ConfirmDialog } from '../../components/ui/ConfirmDialog';
import { FormField } from '../../components/ui/FormField';
import { KpiCard } from '../../components/ui/KpiCard';
import { NumericInput } from '../../components/ui/NumericInput';
import { ProjectContextBar } from '../../components/ui/ProjectContextBar';
import { SegmentedControl } from '../../components/ui/SegmentedControl';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCheckbox } from '../../components/ui/TechnicalCheckbox';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import {
  autoGenerateGantt,
  createScheduleTask,
  deleteScheduleTask,
  getGantt,
  getInvestmentCurve,
  resetDefaultDependencies,
  updateScheduleTask,
  updateTaskCrew,
  updateTaskDependencies,
  updateWorkCalendar,
} from '../../services/planningService';
import { fetchProjectDetail, fetchProjects } from '../../services/projectService';
import type {
  AutoGenerateMode,
  CreateProjectWorkHolidayRequest,
  CreateScheduleTaskRequest,
  CurveCurrencyMode,
  CurveIndexType,
  GanttChart,
  GanttDetailLevel,
  InvestmentCurve,
  PlanningSubView,
  ScheduleTask,
  UpdateScheduleTaskRequest,
  UpdateTaskCrewRequest,
  UpdateTaskDependenciesRequest,
} from '../../types/planning';
import type { ProjectDetail, ProjectSummary } from '../../types/projects';
import { GanttChartView } from './GanttChartView';
import { useNonceTrigger } from '../workspace/useNonceTrigger';
import { InvestmentCurveView } from './InvestmentCurveView';
import { formatNumber } from '../../utils/formatters';
import styles from './Planning.module.css';
import { TaskCrewAndDependenciesModal } from './TaskCrewAndDependenciesModal';
import { WorkforceHistogramView } from './WorkforceHistogramView';

interface PlanningModuleProps {
  initialProjectId: string | null;
  initialVersionId: string | null;
  activeSubView: PlanningSubView;
  onSubViewChange: (view: PlanningSubView) => void;
  openNewTaskNonce: number;
  openAutoGenerateNonce: number;
  onNotify: (code: string, message: string) => void;
}

type WorkweekMode = 'MON_FRI' | 'MON_SAT';

const SUB_VIEW_OPTIONS = [
  { value: 'gantt' as const, label: 'Cronograma Gantt' },
  { value: 'histogram' as const, label: 'Histograma MO' },
  { value: 'curve' as const, label: 'Curva de Inversión (S)' },
];

const WORKWEEK_OPTIONS = [
  { value: 'MON_FRI' as const, label: 'Lun–Vie (8h)' },
  { value: 'MON_SAT' as const, label: 'Lun–Sáb (8h)' },
];

const DETAIL_LEVEL_OPTIONS = [
  { value: 'CHAPTERS' as const, label: 'Vista por Rubros' },
  { value: 'ITEMS' as const, label: 'Desglose por Ítems' },
];

export function PlanningModule({
  initialProjectId,
  initialVersionId,
  activeSubView,
  onSubViewChange,
  openNewTaskNonce,
  openAutoGenerateNonce,
  onNotify,
}: PlanningModuleProps) {
  const [projects, setProjects] = useState<ProjectSummary[]>([]);
  const [selectedProjectId, setSelectedProjectId] = useState<string>(initialProjectId ?? '');
  const [projectDetail, setProjectDetail] = useState<ProjectDetail | null>(null);
  const [selectedVersionId, setSelectedVersionId] = useState<string>(initialVersionId ?? '');

  const [gantt, setGantt] = useState<GanttChart | null>(null);
  const [curve, setCurve] = useState<InvestmentCurve | null>(null);
  const [currencyMode, setCurrencyMode] = useState<CurveCurrencyMode>('BASE');
  const [indexType, setIndexType] = useState<CurveIndexType>('NONE');
  const [basePeriod, setBasePeriod] = useState('');

  const [detailLevel, setDetailLevel] = useState<GanttDetailLevel>('CHAPTERS');
  const [expandedChapterIds, setExpandedChapterIds] = useState<Set<string>>(() => new Set());
  const [lastLaborCostDeltaBase, setLastLaborCostDeltaBase] = useState(0);

  const [loading, setLoading] = useState(false);
  const [calendarBusy, setCalendarBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const [taskModalOpen, setTaskModalOpen] = useState(false);
  const [editingTask, setEditingTask] = useState<ScheduleTask | null>(null);
  const [modalBusy, setModalBusy] = useState(false);
  const [modalError, setModalError] = useState<string | null>(null);

  const [holidaysModalOpen, setHolidaysModalOpen] = useState(false);
  const [draftHolidays, setDraftHolidays] = useState<CreateProjectWorkHolidayRequest[]>([]);
  const [newHolidayDate, setNewHolidayDate] = useState('');
  const [newHolidayDesc, setNewHolidayDesc] = useState('');

  const [autoModalOpen, setAutoModalOpen] = useState(false);
  const [autoStartDate, setAutoStartDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [autoLevel, setAutoLevel] = useState<AutoGenerateMode>('CHAPTER_WITH_ITEMS');
  const [autoDurationStr, setAutoDurationStr] = useState('10');
  const [autoSyncLaborToApu, setAutoSyncLaborToApu] = useState(true);
  const [autoReplaceExisting, setAutoReplaceExisting] = useState(true);

  const [deletingTask, setDeletingTask] = useState<ScheduleTask | null>(null);

  useEffect(() => {
    let active = true;
    fetchProjects()
      .then((list) => {
        if (!active) return;
        setProjects(list);
        setSelectedProjectId((prev) => {
          if (prev && list.some((p) => p.id === prev)) return prev;
          if (initialProjectId && list.some((p) => p.id === initialProjectId)) return initialProjectId;
          return list[0]?.id ?? '';
        });
      })
      .catch((err: unknown) => {
        if (active) {
          setError(err instanceof Error ? err.message : 'No se pudieron cargar los proyectos.');
        }
      });
    return () => {
      active = false;
    };
  }, [initialProjectId]);

  useEffect(() => {
    if (!selectedProjectId) {
      setProjectDetail(null);
      setSelectedVersionId('');
      return;
    }
    let active = true;
    fetchProjectDetail(selectedProjectId)
      .then((detail) => {
        if (!active) return;
        setProjectDetail(detail);
        setSelectedVersionId((prev) => {
          if (prev && detail.versions.some((v) => v.id === prev)) return prev;
          if (initialVersionId && detail.versions.some((v) => v.id === initialVersionId)) {
            return initialVersionId;
          }
          return detail.selectedVersion?.id ?? detail.versions[0]?.id ?? '';
        });
      })
      .catch((err: unknown) => {
        if (active) {
          setError(err instanceof Error ? err.message : 'No se pudo cargar el detalle del proyecto.');
        }
      });
    return () => {
      active = false;
    };
  }, [selectedProjectId, initialVersionId]);

  const loadPlanningData = useCallback(async () => {
    if (!selectedProjectId || !selectedVersionId) {
      setGantt(null);
      setCurve(null);
      return;
    }
    setLoading(true);
    setError(null);
    try {
      const [ganttRes, curveRes] = await Promise.all([
        getGantt(selectedProjectId, selectedVersionId),
        getInvestmentCurve(
          selectedProjectId,
          selectedVersionId,
          currencyMode,
          indexType,
          indexType === 'NONE' ? null : basePeriod || null,
        ),
      ]);
      setGantt(ganttRes);
      setCurve(curveRes);
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : 'Error al cargar planificación y curva.');
    } finally {
      setLoading(false);
    }
  }, [selectedProjectId, selectedVersionId, currencyMode, indexType, basePeriod]);

  useEffect(() => {
    void loadPlanningData();
  }, [loadPlanningData]);

  useNonceTrigger(openNewTaskNonce, Boolean(selectedProjectId && selectedVersionId), () => {
    setEditingTask(null);
    setModalError(null);
    setLastLaborCostDeltaBase(0);
    setTaskModalOpen(true);
  });

  useNonceTrigger(openAutoGenerateNonce, Boolean(selectedProjectId && selectedVersionId), () => {
    setModalError(null);
    setAutoModalOpen(true);
  });

  const refreshCurve = useCallback(async () => {
    if (!selectedProjectId || !selectedVersionId) return;
    try {
      const curveRes = await getInvestmentCurve(
        selectedProjectId,
        selectedVersionId,
        currencyMode,
        indexType,
        indexType === 'NONE' ? null : basePeriod || null,
      );
      setCurve(curveRes);
    } catch {
      // Curve refresh error surfaced on next full load
    }
  }, [selectedProjectId, selectedVersionId, currencyMode, indexType, basePeriod]);

  const handleToggleChapter = (chapterTaskId: string) => {
    setExpandedChapterIds((prev) => {
      const next = new Set(prev);
      if (next.has(chapterTaskId)) {
        next.delete(chapterTaskId);
      } else {
        next.add(chapterTaskId);
      }
      return next;
    });
  };

  const handleCalendarChange = async (
    nextStartDate: string | null,
    nextIncludeSaturdays: boolean,
    nextHolidays?: CreateProjectWorkHolidayRequest[] | null,
  ) => {
    if (!selectedProjectId || !selectedVersionId || !gantt) return;
    setCalendarBusy(true);
    setError(null);
    try {
      const updated = await updateWorkCalendar(selectedProjectId, selectedVersionId, {
        workdayHours: gantt.workdayHours ?? 8,
        includeSaturdays: nextIncludeSaturdays,
        projectStartDate: nextStartDate,
        holidays: nextHolidays ?? undefined,
      });
      setGantt(updated);
      onNotify(
        'CALENDARIO',
        `Calendario actualizado (${nextIncludeSaturdays ? 'Lun–Sáb 8h' : 'Lun–Vie 8h'}).`,
      );
      await refreshCurve();
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : 'No se pudo actualizar el calendario.');
    } finally {
      setCalendarBusy(false);
    }
  };

  const handleResetDefaultDependencies = async () => {
    if (!selectedProjectId || !selectedVersionId) return;
    setCalendarBusy(true);
    setError(null);
    try {
      const updated = await resetDefaultDependencies(selectedProjectId, selectedVersionId);
      setGantt(updated);
      onNotify('CPM-RESET', 'Precedencias constructivas de catálogo restauradas.');
      await refreshCurve();
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : 'No se pudieron restaurar las precedencias.');
    } finally {
      setCalendarBusy(false);
    }
  };

  const handleOpenHolidaysModal = () => {
    setDraftHolidays(
      (gantt?.holidays ?? []).map((h) => ({
        holidayDate: h.holidayDate,
        description: h.description,
      })),
    );
    setNewHolidayDate('');
    setNewHolidayDesc('');
    setModalError(null);
    setHolidaysModalOpen(true);
  };

  const handleAddHolidayRow = () => {
    setModalError(null);
    if (!newHolidayDate || !newHolidayDesc.trim()) {
      setModalError('Ingrese fecha y descripción del día no laborable.');
      return;
    }
    if (draftHolidays.some((h) => h.holidayDate === newHolidayDate)) {
      setModalError(`La fecha ${newHolidayDate} ya está cargada en la lista.`);
      return;
    }
    setDraftHolidays((prev) =>
      [...prev, { holidayDate: newHolidayDate, description: newHolidayDesc.trim() }].sort((a, b) =>
        a.holidayDate.localeCompare(b.holidayDate),
      ),
    );
    setNewHolidayDate('');
    setNewHolidayDesc('');
  };

  const handleSaveHolidays = async () => {
    if (!gantt) return;
    setModalBusy(true);
    setModalError(null);
    try {
      await handleCalendarChange(
        gantt.projectStartDate,
        Boolean(gantt.includeSaturdays),
        draftHolidays,
      );
      setHolidaysModalOpen(false);
    } catch (err: unknown) {
      setModalError(err instanceof Error ? err.message : 'No se pudieron guardar los feriados.');
    } finally {
      setModalBusy(false);
    }
  };

  const handleCreateTask = async (payload: CreateScheduleTaskRequest) => {
    if (!selectedProjectId || !selectedVersionId) return;
    setModalBusy(true);
    setModalError(null);
    try {
      const created = await createScheduleTask(selectedProjectId, selectedVersionId, payload);
      setTaskModalOpen(false);
      onNotify(created.taskCode, `Tarea '${created.name}' creada en el cronograma.`);
      await loadPlanningData();
    } catch (err: unknown) {
      setModalError(err instanceof Error ? err.message : 'No se pudo crear la tarea.');
    } finally {
      setModalBusy(false);
    }
  };

  const handleUpdateTask = async (taskId: string, payload: UpdateScheduleTaskRequest) => {
    if (!selectedProjectId || !selectedVersionId) return;
    setModalBusy(true);
    setModalError(null);
    try {
      const updated = await updateScheduleTask(selectedProjectId, selectedVersionId, taskId, payload);
      setTaskModalOpen(false);
      setEditingTask(null);
      onNotify(updated.taskCode, `Tarea '${updated.name}' actualizada.`);
      await loadPlanningData();
    } catch (err: unknown) {
      setModalError(err instanceof Error ? err.message : 'No se pudo actualizar la tarea.');
    } finally {
      setModalBusy(false);
    }
  };

  const handleUpdateCrew = async (taskId: string, payload: UpdateTaskCrewRequest) => {
    if (!selectedProjectId || !selectedVersionId) return;
    setModalBusy(true);
    setModalError(null);
    try {
      const updatedGantt = await updateTaskCrew(selectedProjectId, selectedVersionId, taskId, payload);
      setGantt(updatedGantt);
      const deltaBase = updatedGantt.laborCostDeltaBase ?? 0;
      setLastLaborCostDeltaBase(deltaBase);
      const refreshedTask = updatedGantt.tasks.find((t) => t.id === taskId) ?? null;
      setEditingTask(refreshedTask);
      onNotify(
        refreshedTask?.taskCode ?? 'CUADRILLA',
        `Cuadrilla actualizada · Impacto MO: ${deltaBase >= 0 ? '+' : ''}${updatedGantt.baseCurrencyCode} ${formatNumber(deltaBase)}.`,
      );
      await refreshCurve();
    } catch (err: unknown) {
      setModalError(err instanceof Error ? err.message : 'No se pudo actualizar la cuadrilla.');
    } finally {
      setModalBusy(false);
    }
  };

  const handleUpdateDependencies = async (
    taskId: string,
    payload: UpdateTaskDependenciesRequest,
  ) => {
    if (!selectedProjectId || !selectedVersionId) return;
    setModalBusy(true);
    setModalError(null);
    try {
      const updatedGantt = await updateTaskDependencies(
        selectedProjectId,
        selectedVersionId,
        taskId,
        payload,
      );
      setGantt(updatedGantt);
      const refreshedTask = updatedGantt.tasks.find((t) => t.id === taskId) ?? null;
      setEditingTask(refreshedTask);
      onNotify(
        refreshedTask?.taskCode ?? 'CPM-DEPS',
        `Precedencias actualizadas y Ruta Crítica recalculada.`,
      );
      await refreshCurve();
    } catch (err: unknown) {
      setModalError(err instanceof Error ? err.message : 'No se pudieron actualizar las precedencias.');
    } finally {
      setModalBusy(false);
    }
  };

  const handleConfirmDelete = async () => {
    if (!deletingTask || !selectedProjectId || !selectedVersionId) return;
    setModalBusy(true);
    setError(null);
    try {
      await deleteScheduleTask(selectedProjectId, selectedVersionId, deletingTask.id);
      const code = deletingTask.taskCode;
      setDeletingTask(null);
      onNotify(code, `Tarea '${code}' eliminada del cronograma.`);
      await loadPlanningData();
    } catch (err: unknown) {
      setError(err instanceof Error ? err.message : 'No se pudo eliminar la tarea.');
      setDeletingTask(null);
    } finally {
      setModalBusy(false);
    }
  };

  const handleAutoGenerateSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (!selectedProjectId || !selectedVersionId) return;
    const durationDays = Math.max(1, Math.round(Number(autoDurationStr || '10')));
    setModalBusy(true);
    setModalError(null);
    try {
      const updated = await autoGenerateGantt(selectedProjectId, selectedVersionId, {
        startDate: autoStartDate,
        level: autoLevel,
        defaultDurationDays: durationDays,
        syncLaborToApu: autoSyncLaborToApu && versionIsMutable,
        replaceExisting: autoReplaceExisting,
      });
      setGantt(updated);
      setAutoModalOpen(false);
      onNotify('GANTT-AUTO', `Cronograma actualizado (${updated.tasks.length} tareas).`);
      await refreshCurve();
    } catch (err: unknown) {
      setModalError(err instanceof Error ? err.message : 'No se pudo autogenerar el cronograma.');
    } finally {
      setModalBusy(false);
    }
  };

  const selectedVersion = projectDetail?.versions.find((v) => v.id === selectedVersionId);
  const versionIsMutable = selectedVersion?.status === 'BORRADOR';

  const workweekMode: WorkweekMode = gantt?.includeSaturdays ? 'MON_SAT' : 'MON_FRI';
  const totalWorkingDays = gantt?.totalWorkingDays ?? gantt?.totalDurationDays ?? 0;
  const totalCalendarDays = gantt?.totalCalendarDays ?? gantt?.totalDurationDays ?? 0;
  const totalRoundingSlack = gantt?.totalRoundingSlackDays ?? 0;
  const criticalTaskCount =
    gantt?.criticalTaskCount ?? gantt?.tasks.filter((t) => t.isCritical).length ?? 0;
  const peakOfficials = gantt?.peakOfficials ?? 0;
  const peakHelpers = gantt?.peakHelpers ?? 0;

  return (
    <div className={styles.container}>
      <ProjectContextBar
        ariaLabel="Contexto de planificación y vista activa"
        left={
          <>
            <FormField label="Proyecto" htmlFor="planning-project-select" className={styles.fieldWrap}>
              <TechnicalSelect
                id="planning-project-select"
                value={selectedProjectId}
                onChange={(e) => {
                  setSelectedProjectId(e.target.value);
                  setSelectedVersionId('');
                }}
              >
                {projects.length === 0 ? (
                  <option value="">Sin proyectos disponibles</option>
                ) : (
                  projects.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.code} — {p.name}
                    </option>
                  ))
                )}
              </TechnicalSelect>
            </FormField>

            <FormField
              label="Versión de presupuesto"
              htmlFor="planning-version-select"
              className={styles.versionWrap}
            >
              <TechnicalSelect
                id="planning-version-select"
                value={selectedVersionId}
                onChange={(e) => setSelectedVersionId(e.target.value)}
                disabled={!projectDetail}
              >
                {projectDetail?.versions.map((v) => (
                  <option key={v.id} value={v.id}>
                    {v.versionCode} ({v.status})
                  </option>
                ))}
              </TechnicalSelect>
            </FormField>

            {selectedVersion ? (
              <div className={styles.badgeAnchor}>
                <StatusBadge
                  label={selectedVersion.status}
                  variant={selectedVersion.status === 'BORRADOR' ? 'outline' : 'solid'}
                />
              </div>
            ) : null}
          </>
        }
        right={
          <SegmentedControl
            ariaLabel="Vistas de planificación"
            roleMode="tablist"
            options={SUB_VIEW_OPTIONS}
            value={activeSubView}
            onChange={onSubViewChange}
          />
        }
      />

      {error ? (
        <div className={styles.errorBox} role="alert">
          {error}
        </div>
      ) : null}

      {activeSubView === 'gantt' && gantt ? (
        <>
          <div className={styles.calendarBar} aria-label="Controles de calendario y nivel de detalle">
            <div className={styles.calendarGroup}>
              <FormField
                label="Inicio de obra"
                htmlFor="planning-start-date"
                className={styles.dateFieldWrap}
              >
                <TechnicalInput
                  id="planning-start-date"
                  type="date"
                  mono
                  value={gantt.projectStartDate ?? ''}
                  disabled={!versionIsMutable || calendarBusy}
                  onChange={(e) => {
                    if (e.target.value) {
                      void handleCalendarChange(e.target.value, Boolean(gantt.includeSaturdays));
                    }
                  }}
                />
              </FormField>

              <FormField label="Días laborales">
                <SegmentedControl
                  ariaLabel="Jornada semanal laboral"
                  options={WORKWEEK_OPTIONS}
                  value={workweekMode}
                  onChange={(nextMode) => {
                    if (!versionIsMutable || calendarBusy) return;
                    void handleCalendarChange(gantt.projectStartDate, nextMode === 'MON_SAT');
                  }}
                />
              </FormField>

              <FormField label="Nivel de detalle">
                <SegmentedControl
                  ariaLabel="Nivel de detalle del cronograma"
                  options={DETAIL_LEVEL_OPTIONS}
                  value={detailLevel}
                  onChange={setDetailLevel}
                />
              </FormField>
            </div>

            <div className={styles.actionsRow}>
              <TechnicalButton
                variant="secondary"
                size="md"
                onClick={handleOpenHolidaysModal}
                disabled={calendarBusy}
              >
                Feriados ({gantt.holidays?.length ?? 0})
              </TechnicalButton>
              <TechnicalButton
                variant="secondary"
                size="md"
                onClick={() => void handleResetDefaultDependencies()}
                disabled={calendarBusy || gantt.tasks.length === 0}
              >
                Restaurar precedencias
              </TechnicalButton>
            </div>
          </div>

          <div className={styles.kpiGrid}>
            <KpiCard
              label="Plazo Total Obra"
              value={`${totalWorkingDays} días háb.`}
              secondary={
                gantt.projectEndDate
                  ? `Fin estimado: ${gantt.projectEndDate} (${totalCalendarDays} d cal.)`
                  : 'Sin rango definido'
              }
            />
            <KpiCard
              label="Holgura por Redondeo"
              value={`${formatNumber(totalRoundingSlack)} días`}
              secondary="Remanente acumulado por redondeo a día entero"
            />
            <KpiCard
              label="Ruta Crítica"
              value={`${criticalTaskCount} tareas`}
              secondary="Holgura CPM = 0 días"
            />
            <KpiCard
              label="Pico de Personal"
              value={`${peakOfficials} Of · ${peakHelpers} Ay`}
              secondary="Máximo simultáneo en obra"
            />
          </div>
        </>
      ) : null}

      {loading && !gantt && !curve ? (
        <p className={styles.emptyText}>Calculando cronograma y curva de inversión...</p>
      ) : activeSubView === 'gantt' && gantt ? (
        <GanttChartView
          gantt={gantt}
          detailLevel={detailLevel}
          expandedChapterIds={expandedChapterIds}
          onToggleChapter={handleToggleChapter}
          onEditTask={(task) => {
            setEditingTask(task);
            setLastLaborCostDeltaBase(0);
            setModalError(null);
            setTaskModalOpen(true);
          }}
          onDeleteTask={(task) => setDeletingTask(task)}
          onOpenNewTask={() => {
            setEditingTask(null);
            setLastLaborCostDeltaBase(0);
            setModalError(null);
            setTaskModalOpen(true);
          }}
          onOpenAutoGenerate={() => {
            setModalError(null);
            setAutoModalOpen(true);
          }}
        />
      ) : activeSubView === 'histogram' && gantt ? (
        <WorkforceHistogramView gantt={gantt} />
      ) : activeSubView === 'curve' && curve ? (
        <InvestmentCurveView
          curve={curve}
          currencyMode={currencyMode}
          indexType={indexType}
          basePeriod={basePeriod}
          onCurrencyChange={setCurrencyMode}
          onIndexTypeChange={(idx) => {
            setIndexType(idx);
            if (idx === 'NONE') {
              setBasePeriod('');
            }
          }}
          onBasePeriodChange={setBasePeriod}
        />
      ) : (
        <div className={styles.emptyState}>
          <p className={styles.emptyText}>
            Seleccione un proyecto y una versión de presupuesto para visualizar su cronograma Gantt,
            Histograma de Mano de Obra y Curva de Inversión.
          </p>
        </div>
      )}

      {taskModalOpen && gantt ? (
        <TaskCrewAndDependenciesModal
          existingTasks={gantt.tasks}
          budgetLinks={gantt.budgetLinks}
          editingTask={editingTask}
          workdayHours={gantt.workdayHours ?? 8}
          baseCurrencyCode={gantt.baseCurrencyCode}
          versionIsMutable={versionIsMutable}
          lastLaborCostDeltaBase={lastLaborCostDeltaBase}
          busy={modalBusy}
          error={modalError}
          onClose={() => {
            setTaskModalOpen(false);
            setEditingTask(null);
            setModalError(null);
          }}
          onCreate={handleCreateTask}
          onUpdate={handleUpdateTask}
          onUpdateCrew={handleUpdateCrew}
          onUpdateDependencies={handleUpdateDependencies}
        />
      ) : null}

      {holidaysModalOpen ? (
        <TechnicalModal
          title="Días No Laborables y Feriados de Obra"
          code="GANTT-HOL"
          onClose={() => setHolidaysModalOpen(false)}
          footer={
            <>
              <TechnicalButton
                variant="secondary"
                onClick={() => setHolidaysModalOpen(false)}
                disabled={modalBusy}
              >
                Cancelar
              </TechnicalButton>
              <TechnicalButton
                variant="primary"
                onClick={() => void handleSaveHolidays()}
                disabled={modalBusy || !versionIsMutable}
              >
                {modalBusy ? 'Aplicando...' : 'Aplicar feriados'}
              </TechnicalButton>
            </>
          }
        >
          <div className={styles.modalBodyStack}>
            {modalError ? (
              <div className={styles.errorBox} role="alert">
                {modalError}
              </div>
            ) : null}

            <div className={styles.formGrid}>
              <FormField label="Fecha feriado" htmlFor="holiday-date-input">
                <TechnicalInput
                  id="holiday-date-input"
                  type="date"
                  mono
                  value={newHolidayDate}
                  onChange={(e) => setNewHolidayDate(e.target.value)}
                  disabled={!versionIsMutable}
                />
              </FormField>

              <FormField label="Descripción" htmlFor="holiday-desc-input">
                <TechnicalInput
                  id="holiday-desc-input"
                  type="text"
                  value={newHolidayDesc}
                  onChange={(e) => setNewHolidayDesc(e.target.value)}
                  placeholder="Ej.: Día de la Independencia"
                  maxLength={200}
                  disabled={!versionIsMutable}
                />
              </FormField>
            </div>

            <div className={styles.actionsRow}>
              <TechnicalButton
                variant="secondary"
                size="sm"
                onClick={handleAddHolidayRow}
                disabled={!versionIsMutable}
              >
                Agregar feriado
              </TechnicalButton>
            </div>

            {draftHolidays.length === 0 ? (
              <p className={styles.emptyText}>No hay días no laborables configurados.</p>
            ) : (
              <div className={styles.taskTableWrap}>
                <table className={styles.table}>
                  <thead>
                    <tr>
                      <th>Fecha</th>
                      <th>Descripción</th>
                      <th>Acción</th>
                    </tr>
                  </thead>
                  <tbody>
                    {draftHolidays.map((h) => (
                      <tr key={h.holidayDate}>
                        <td className={styles.codeCell}>{h.holidayDate}</td>
                        <td>{h.description}</td>
                        <td>
                          <TechnicalButton
                            variant="danger"
                            size="sm"
                            disabled={!versionIsMutable}
                            onClick={() =>
                              setDraftHolidays((prev) =>
                                prev.filter((item) => item.holidayDate !== h.holidayDate),
                              )
                            }
                          >
                            Quitar
                          </TechnicalButton>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </TechnicalModal>
      ) : null}

      {autoModalOpen ? (
        <TechnicalModal
          title="Autogenerar Cronograma Constructivo desde Presupuesto"
          code="GANTT-AUTO"
          onClose={() => setAutoModalOpen(false)}
          footer={
            <>
              <TechnicalButton
                variant="secondary"
                onClick={() => setAutoModalOpen(false)}
                disabled={modalBusy}
              >
                Cancelar
              </TechnicalButton>
              <TechnicalButton
                type="submit"
                form="autogenerate-gantt-form"
                variant="primary"
                disabled={modalBusy}
              >
                {modalBusy ? 'Generando...' : 'Generar cronograma'}
              </TechnicalButton>
            </>
          }
        >
          <form
            id="autogenerate-gantt-form"
            className={styles.formGrid}
            onSubmit={(e) => void handleAutoGenerateSubmit(e)}
          >
            {modalError ? (
              <div className={`${styles.errorBox} ${styles.formFull}`} role="alert">
                {modalError}
              </div>
            ) : null}

            <FormField label="Fecha inicio de obra" htmlFor="auto-start-input" required>
              <TechnicalInput
                id="auto-start-input"
                type="date"
                mono
                value={autoStartDate}
                onChange={(e) => setAutoStartDate(e.target.value)}
                required
              />
            </FormField>

            <FormField label="Duración fallback (ítems sin rend.)" htmlFor="auto-duration-input">
              <NumericInput
                id="auto-duration-input"
                value={autoDurationStr}
                onChange={setAutoDurationStr}
                maxDecimals={0}
                unit="días"
                ariaLabel="Duración fallback (días)"
              />
            </FormField>

            <FormField
              label="Modo constructivo"
              htmlFor="auto-level-select"
              hint="Inyecta precedencias constructivas del catálogo con tiempos técnicos de fraguado/secado y calcula Ruta Crítica (CPM)."
              className={styles.formFull}
            >
              <TechnicalSelect
                id="auto-level-select"
                value={autoLevel}
                onChange={(e) => setAutoLevel(e.target.value as AutoGenerateMode)}
              >
                <option value="CHAPTER_WITH_ITEMS">
                  Rubros con desglose completo por Ítem (Recomendado CPM)
                </option>
                <option value="CHAPTER_ONLY">Solo Rubros resumen con precedencias</option>
              </TechnicalSelect>
            </FormField>

            <div className={styles.formFull}>
              <TechnicalCheckbox
                id="auto-sync-labor-apu"
                checked={autoSyncLaborToApu}
                disabled={!versionIsMutable}
                onChange={setAutoSyncLaborToApu}
                label="Sincronizar horas facturadas de Mano de Obra al APU (solo BORRADOR)"
              />
            </div>

            <div className={styles.formFull}>
              <TechnicalCheckbox
                id="auto-replace-existing"
                checked={autoReplaceExisting}
                onChange={setAutoReplaceExisting}
                label="Reemplazar tareas existentes del cronograma"
              />
            </div>
          </form>
        </TechnicalModal>
      ) : null}

      {deletingTask ? (
        <ConfirmDialog
          title="Eliminar Tarea del Cronograma"
          message={`¿Confirma eliminar la tarea ${deletingTask.taskCode} (${deletingTask.name})? Si otra tarea depende de ella, deberá retirar primero la dependencia.`}
          confirmLabel="Eliminar tarea"
          busy={modalBusy}
          onCancel={() => setDeletingTask(null)}
          onConfirm={() => void handleConfirmDelete()}
        />
      ) : null}
    </div>
  );
}
