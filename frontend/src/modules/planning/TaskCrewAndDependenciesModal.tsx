import { useMemo, useState, type FormEvent } from 'react';
import { FormField } from '../../components/ui/FormField';
import { NumericInput } from '../../components/ui/NumericInput';
import { SegmentedControl } from '../../components/ui/SegmentedControl';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import type {
  BudgetLinkOption,
  CreateScheduleTaskRequest,
  ScheduleDependencyType,
  ScheduleTask,
  ScheduleTaskDependencyInput,
  UpdateScheduleTaskRequest,
  UpdateTaskCrewRequest,
  UpdateTaskDependenciesRequest,
} from '../../types/planning';
import { formatNumber } from '../../utils/formatters';
import styles from './Planning.module.css';

type ModalTab = 'crew' | 'dependencies';

interface EditableDependencyRow {
  predecessorTaskId: string;
  predecessorTaskCode: string;
  predecessorTaskName: string;
  dependencyType: ScheduleDependencyType;
  lagDays: number;
  isFromTemplate: boolean;
  isManualOverride: boolean;
}

interface TaskCrewAndDependenciesModalProps {
  existingTasks: ScheduleTask[];
  budgetLinks: BudgetLinkOption[];
  editingTask: ScheduleTask | null;
  workdayHours: number;
  baseCurrencyCode: string;
  versionIsMutable: boolean;
  lastLaborCostDeltaBase: number;
  busy: boolean;
  error: string | null;
  onClose: () => void;
  onCreate: (payload: CreateScheduleTaskRequest) => Promise<void>;
  onUpdate: (taskId: string, payload: UpdateScheduleTaskRequest) => Promise<void>;
  onUpdateCrew: (taskId: string, payload: UpdateTaskCrewRequest) => Promise<void>;
  onUpdateDependencies: (taskId: string, payload: UpdateTaskDependenciesRequest) => Promise<void>;
}

const MODAL_TABS = [
  { value: 'crew' as const, label: 'Mano de Obra y Plazo' },
  { value: 'dependencies' as const, label: 'Precedencias Constructivas' },
];

const DEP_TYPE_LABELS: Record<ScheduleDependencyType, string> = {
  FS: 'Fin–Inicio (FS)',
  SS: 'Inicio–Inicio (SS)',
  FF: 'Fin–Fin (FF)',
};

function encodeLinkValue(task: ScheduleTask | null): string {
  if (!task) return '';
  if (task.projectItemId) return `ITEM:${task.projectItemId}`;
  if (task.projectSubChapterId) return `SUBCHAPTER:${task.projectSubChapterId}`;
  if (task.projectChapterId) return `CHAPTER:${task.projectChapterId}`;
  return '';
}

function decodeLinkValue(value: string): {
  projectChapterId: string | null;
  projectSubChapterId: string | null;
  projectItemId: string | null;
} {
  if (!value) {
    return { projectChapterId: null, projectSubChapterId: null, projectItemId: null };
  }
  const [level, id] = value.split(':');
  if (level === 'CHAPTER') {
    return { projectChapterId: id, projectSubChapterId: null, projectItemId: null };
  }
  if (level === 'SUBCHAPTER') {
    return { projectChapterId: null, projectSubChapterId: id, projectItemId: null };
  }
  if (level === 'ITEM') {
    return { projectChapterId: null, projectSubChapterId: null, projectItemId: id };
  }
  return { projectChapterId: null, projectSubChapterId: null, projectItemId: null };
}

function todayIso(): string {
  return new Date().toISOString().slice(0, 10);
}

function addDaysIso(isoDate: string, days: number): string {
  const dt = new Date(`${isoDate}T00:00:00Z`);
  dt.setUTCDate(dt.getUTCDate() + days);
  return dt.toISOString().slice(0, 10);
}

function buildInitialDeps(
  editingTask: ScheduleTask | null,
  existingTasks: ScheduleTask[],
): EditableDependencyRow[] {
  if (!editingTask) return [];
  const taskMap = new Map(existingTasks.map((t) => [t.id, t]));

  if (editingTask.dependencies && editingTask.dependencies.length > 0) {
    return editingTask.dependencies.map((d) => {
      const pred = taskMap.get(d.predecessorTaskId);
      return {
        predecessorTaskId: d.predecessorTaskId,
        predecessorTaskCode: pred?.taskCode ?? d.predecessorTaskCode,
        predecessorTaskName: pred?.name ?? d.predecessorTaskCode,
        dependencyType: d.dependencyType,
        lagDays: d.lagDays,
        isFromTemplate: d.isFromTemplate,
        isManualOverride: d.isManualOverride,
      };
    });
  }

  if (editingTask.predecessorTaskId) {
    const pred = taskMap.get(editingTask.predecessorTaskId);
    return [
      {
        predecessorTaskId: editingTask.predecessorTaskId,
        predecessorTaskCode: pred?.taskCode ?? editingTask.predecessorTaskCode ?? '',
        predecessorTaskName: pred?.name ?? editingTask.predecessorTaskCode ?? '',
        dependencyType: 'FS',
        lagDays: 0,
        isFromTemplate: false,
        isManualOverride: true,
      },
    ];
  }

  return [];
}

export function TaskCrewAndDependenciesModal({
  existingTasks,
  budgetLinks,
  editingTask,
  workdayHours,
  baseCurrencyCode,
  versionIsMutable,
  lastLaborCostDeltaBase,
  busy,
  error,
  onClose,
  onCreate,
  onUpdate,
  onUpdateCrew,
  onUpdateDependencies,
}: TaskCrewAndDependenciesModalProps) {
  const [activeTab, setActiveTab] = useState<ModalTab>('crew');

  const defaultStart = editingTask?.startDate ?? todayIso();
  const defaultEnd = editingTask?.endDate ?? addDaysIso(defaultStart, 29);

  const [name, setName] = useState(editingTask?.name ?? '');
  const [startDate, setStartDate] = useState(defaultStart);
  const [endDate, setEndDate] = useState(defaultEnd);
  const [progressStr, setProgressStr] = useState(
    editingTask ? String(editingTask.manualProgressPercent) : '0',
  );
  const [linkValue, setLinkValue] = useState(encodeLinkValue(editingTask));

  const [officialsStr, setOfficialsStr] = useState(
    String(editingTask?.assignedOfficials ?? editingTask?.defaultOfficials ?? 1),
  );
  const [helpersStr, setHelpersStr] = useState(
    String(editingTask?.assignedHelpers ?? editingTask?.defaultHelpers ?? 1),
  );

  const [depRows, setDepRows] = useState<EditableDependencyRow[]>(() =>
    buildInitialDeps(editingTask, existingTasks),
  );
  const [newPredId, setNewPredId] = useState('');
  const [newDepType, setNewDepType] = useState<ScheduleDependencyType>('FS');
  const [newLagStr, setNewLagStr] = useState('0');

  const [localError, setLocalError] = useState<string | null>(null);

  const predecessorCandidates = useMemo(
    () =>
      existingTasks.filter(
        (t) => t.id !== editingTask?.id && !depRows.some((d) => d.predecessorTaskId === t.id),
      ),
    [existingTasks, editingTask, depRows],
  );

  const parsedOfficials = Math.max(0, Math.round(Number(officialsStr || '0')));
  const parsedHelpers = Math.max(0, Math.round(Number(helpersStr || '0')));

  const livePreview = useMemo(() => {
    if (!editingTask) return null;

    const hOfBase = editingTask.officialHoursPerUnit ?? 0;
    const hAyBase = editingTask.helperHoursPerUnit ?? 0;
    const factor = editingTask.laborConditioningFactor ?? 1;
    const qty = editingTask.itemQuantity ?? 0;
    const hOfEff = hOfBase * factor;
    const hAyEff = hAyBase * factor;
    const hoursPerDay = workdayHours > 0 ? workdayHours : 8;
    const defOf = editingTask.defaultOfficials ?? 0;
    const defAy = editingTask.defaultHelpers ?? 0;
    const maxCrews = editingTask.recommendedMaxCrews ?? 2;

    if ((hOfEff > 0 || hAyEff > 0) && qty > 0) {
      const missingOfficial = hOfEff > 0 && parsedOfficials < 1;
      const missingHelper = hAyEff > 0 && parsedHelpers < 1;
      if (missingOfficial || missingHelper) {
        return {
          rawDays: editingTask.rawDurationDays ?? 0,
          scheduledDays: editingTask.scheduledDurationDays ?? editingTask.durationDays,
          remainderDays: editingTask.roundingRemainderDays ?? 0,
          isOverSaturated: false,
          isCrewImbalanced: false,
          validationHint: missingOfficial
            ? 'Este ítem requiere al menos 1 Oficial asignado.'
            : 'Este ítem requiere al menos 1 Ayudante asignado.',
        };
      }

      const dOf = hOfEff > 0 ? (qty * hOfEff) / (parsedOfficials * hoursPerDay) : 0;
      const dAy = hAyEff > 0 ? (qty * hAyEff) / (parsedHelpers * hoursPerDay) : 0;
      const rawDays = Math.max(dOf, dAy);
      const scheduledDays = rawDays === 0 ? 0 : Math.ceil(rawDays);
      const remainderDays = Math.max(0, scheduledDays - rawDays);

      const isOverSaturated =
        maxCrews > 0 &&
        ((defOf > 0 && parsedOfficials > defOf * maxCrews) ||
          (defAy > 0 && parsedHelpers > defAy * maxCrews));

      let idleRatio = 0;
      if (dOf > 0 && dAy > 0 && rawDays > 0) {
        idleRatio = (rawDays - Math.min(dOf, dAy)) / rawDays;
      } else if (
        (dOf > 0 && dAy === 0 && parsedHelpers > 0) ||
        (dAy > 0 && dOf === 0 && parsedOfficials > 0)
      ) {
        idleRatio = 1;
      }

      return {
        rawDays,
        scheduledDays,
        remainderDays,
        isOverSaturated,
        isCrewImbalanced: idleRatio > 0.35,
        validationHint: null as string | null,
      };
    }

    return {
      rawDays: editingTask.rawDurationDays ?? editingTask.durationDays,
      scheduledDays:
        editingTask.scheduledDurationDays && editingTask.scheduledDurationDays > 0
          ? editingTask.scheduledDurationDays
          : editingTask.durationDays,
      remainderDays: editingTask.roundingRemainderDays ?? 0,
      isOverSaturated: Boolean(editingTask.isOverSaturated),
      isCrewImbalanced: Boolean(editingTask.isCrewImbalanced),
      validationHint: null as string | null,
    };
  }, [editingTask, parsedOfficials, parsedHelpers, workdayHours]);

  const handleApplyRecommended = () => {
    if (!editingTask) return;
    setOfficialsStr(String(editingTask.defaultOfficials ?? 1));
    setHelpersStr(String(editingTask.defaultHelpers ?? 1));
    setLocalError(null);
  };

  const handleAddDependencyRow = () => {
    setLocalError(null);
    if (!newPredId) {
      setLocalError('Seleccione una tarea predecesora para agregar.');
      return;
    }

    const pred = existingTasks.find((t) => t.id === newPredId);
    if (!pred) return;

    const lag = Math.max(0, Math.round(Number(newLagStr || '0')));
    setDepRows((prev) => [
      ...prev,
      {
        predecessorTaskId: pred.id,
        predecessorTaskCode: pred.taskCode,
        predecessorTaskName: pred.name,
        dependencyType: newDepType,
        lagDays: lag,
        isFromTemplate: false,
        isManualOverride: true,
      },
    ]);
    setNewPredId('');
    setNewDepType('FS');
    setNewLagStr('0');
  };

  const handleRemoveDependencyRow = (predId: string) => {
    setDepRows((prev) => prev.filter((d) => d.predecessorTaskId !== predId));
  };

  const handleSaveCrewOnly = async () => {
    if (!editingTask) return;
    setLocalError(null);

    if (livePreview?.validationHint) {
      setLocalError(livePreview.validationHint);
      return;
    }

    await onUpdateCrew(editingTask.id, {
      assignedOfficials: parsedOfficials,
      assignedHelpers: parsedHelpers,
      isManualDateOverride: false,
    });
  };

  const handleSaveDependenciesOnly = async () => {
    if (!editingTask) return;
    setLocalError(null);

    const payload: UpdateTaskDependenciesRequest = {
      dependencies: depRows.map((d) => ({
        predecessorTaskId: d.predecessorTaskId,
        dependencyType: d.dependencyType,
        lagDays: d.lagDays,
        isFromTemplate: false,
        isManualOverride: true,
      })),
    };

    await onUpdateDependencies(editingTask.id, payload);
  };

  const handleGeneralSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setLocalError(null);

    const trimmedName = name.trim();
    if (!trimmedName) {
      setLocalError('El nombre de la tarea es obligatorio.');
      return;
    }

    if (!startDate || !endDate) {
      setLocalError('Las fechas de inicio y fin son obligatorias.');
      return;
    }

    if (endDate < startDate) {
      setLocalError('La fecha de fin no puede ser anterior a la fecha de inicio.');
      return;
    }

    const parsedProgress = Number(progressStr || '0');
    if (Number.isNaN(parsedProgress) || parsedProgress < 0 || parsedProgress > 100) {
      setLocalError('El avance manual debe estar entre 0 y 100 %.');
      return;
    }

    const link = decodeLinkValue(linkValue);
    const depsInput: ScheduleTaskDependencyInput[] = depRows.map((d) => ({
      predecessorTaskId: d.predecessorTaskId,
      dependencyType: d.dependencyType,
      lagDays: d.lagDays,
      isFromTemplate: d.isFromTemplate,
      isManualOverride: d.isManualOverride,
    }));

    if (editingTask) {
      await onUpdate(editingTask.id, {
        name: trimmedName,
        startDate,
        endDate,
        progressPercent: parsedProgress,
        ...link,
        predecessorTaskId: depsInput[0]?.predecessorTaskId ?? null,
        dependencies: depsInput,
        sortOrder: editingTask.sortOrder,
      });
    } else {
      await onCreate({
        name: trimmedName,
        startDate,
        endDate,
        progressPercent: parsedProgress,
        ...link,
        predecessorTaskId: depsInput[0]?.predecessorTaskId ?? null,
        dependencies: depsInput.length > 0 ? depsInput : null,
      });
    }
  };

  const displayError = localError ?? error;
  const isItemWithProductivity = Boolean(
    editingTask &&
      (editingTask.taskLevel === 'ITEM' || editingTask.projectItemId) &&
      ((editingTask.officialHoursPerUnit ?? 0) > 0 ||
        (editingTask.helperHoursPerUnit ?? 0) > 0 ||
        (editingTask.assignedOfficials ?? 0) > 0 ||
        (editingTask.assignedHelpers ?? 0) > 0),
  );

  const deltaAmount = lastLaborCostDeltaBase !== 0 ? lastLaborCostDeltaBase : editingTask?.laborCostDeltaBase ?? 0;

  return (
    <TechnicalModal
      title={
        editingTask
          ? 'Cuadrilla, Duración y Precedencias de Tarea'
          : 'Nueva Tarea del Cronograma'
      }
      code={editingTask ? editingTask.taskCode : 'GANTT-NEW'}
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose} disabled={busy}>
            Cerrar
          </TechnicalButton>
          {editingTask && activeTab === 'dependencies' ? (
            <TechnicalButton
              variant="primary"
              onClick={() => void handleSaveDependenciesOnly()}
              disabled={busy}
            >
              {busy ? 'Recalculando CPM...' : 'Guardar precedencias'}
            </TechnicalButton>
          ) : editingTask && isItemWithProductivity && versionIsMutable ? (
            <TechnicalButton
              variant="primary"
              onClick={() => void handleSaveCrewOnly()}
              disabled={busy}
            >
              {busy ? 'Aplicando cuadrilla...' : 'Aplicar cuadrilla y recalcular'}
            </TechnicalButton>
          ) : (
            <TechnicalButton
              type="submit"
              form="schedule-task-form"
              variant="primary"
              disabled={busy}
            >
              {busy ? 'Guardando...' : editingTask ? 'Guardar cambios' : 'Crear tarea'}
            </TechnicalButton>
          )}
        </>
      }
    >
      <div className={styles.modalBodyStack}>
        <SegmentedControl
          ariaLabel="Secciones de configuración de tarea"
          roleMode="tablist"
          options={MODAL_TABS}
          value={activeTab}
          onChange={setActiveTab}
        />

        {displayError ? (
          <div className={styles.errorBox} role="alert">
            {displayError}
          </div>
        ) : null}

        {activeTab === 'crew' ? (
          <form
            id="schedule-task-form"
            className={styles.modalBodyStack}
            onSubmit={(e) => void handleGeneralSubmit(e)}
          >
            {editingTask ? (
              <div className={styles.crewPanel}>
                <div className={styles.crewHeaderRow}>
                  <div>
                    <div className={styles.panelCaption}>Rendimiento normalizado y cuadrilla</div>
                    <div className={styles.monoMeta}>
                      Oficial: {formatNumber(editingTask.officialHoursPerUnit ?? 0, 3)} h/
                      {editingTask.itemUnit || 'u'} · Ayudante:{' '}
                      {formatNumber(editingTask.helperHoursPerUnit ?? 0, 3)} h/
                      {editingTask.itemUnit || 'u'} · Factor:{' '}
                      {formatNumber(editingTask.laborConditioningFactor ?? 1, 2)}
                    </div>
                    <div className={styles.subMeta}>
                      Cuadrilla recomendada: {editingTask.defaultOfficials ?? 1} Oficiales +{' '}
                      {editingTask.defaultHelpers ?? 1} Ayudantes (máx.{' '}
                      {editingTask.recommendedMaxCrews ?? 2} cuadrillas)
                      {editingTask.productivitySourceReference
                        ? ` · Fuente: ${editingTask.productivitySourceReference}`
                        : ''}
                    </div>
                  </div>
                  <TechnicalButton
                    variant="secondary"
                    size="sm"
                    onClick={handleApplyRecommended}
                    disabled={!versionIsMutable || busy}
                  >
                    Aplicar recomendada
                  </TechnicalButton>
                </div>

                <div className={styles.formGrid}>
                  <FormField label="Oficiales asignados" htmlFor="crew-officials-input">
                    <NumericInput
                      id="crew-officials-input"
                      value={officialsStr}
                      onChange={setOfficialsStr}
                      maxDecimals={0}
                      unit="Of"
                      disabled={!versionIsMutable}
                      ariaLabel="Oficiales asignados"
                    />
                  </FormField>

                  <FormField label="Ayudantes asignados" htmlFor="crew-helpers-input">
                    <NumericInput
                      id="crew-helpers-input"
                      value={helpersStr}
                      onChange={setHelpersStr}
                      maxDecimals={0}
                      unit="Ay"
                      disabled={!versionIsMutable}
                      ariaLabel="Ayudantes asignados"
                    />
                  </FormField>
                </div>

                {livePreview ? (
                  <div className={styles.previewStrip} data-testid="crew-live-preview">
                    <div className={styles.previewMetric}>
                      <span className={styles.previewLabel}>Duración exacta</span>
                      <span className={styles.previewValue}>
                        {formatNumber(livePreview.rawDays)} d
                      </span>
                    </div>
                    <div className={styles.previewMetric}>
                      <span className={styles.previewLabel}>Duración programada</span>
                      <span className={styles.previewValue}>{livePreview.scheduledDays} d</span>
                    </div>
                    <div className={styles.previewMetric}>
                      <span className={styles.previewLabel}>Holgura por redondeo</span>
                      <span className={styles.previewValue}>
                        +{formatNumber(livePreview.remainderDays)} d
                      </span>
                    </div>
                    <div className={styles.previewMetric}>
                      <span className={styles.previewLabel}>Impacto MO en APU</span>
                      <span className={styles.previewValue} data-testid="crew-apu-delta">
                        {deltaAmount >= 0 ? '+' : ''}
                        {baseCurrencyCode} {formatNumber(deltaAmount)}
                      </span>
                    </div>
                  </div>
                ) : null}

                {livePreview && (livePreview.isCrewImbalanced || livePreview.isOverSaturated) ? (
                  <div className={styles.alertRow}>
                    {livePreview.isCrewImbalanced ? (
                      <StatusBadge label="DESBALANCE CUADRILLA" variant="solid" />
                    ) : null}
                    {livePreview.isOverSaturated ? (
                      <StatusBadge label="SATURACIÓN FRENTE" variant="outline" />
                    ) : null}
                  </div>
                ) : null}

                {!versionIsMutable ? (
                  <div className={styles.subMeta}>
                    Versión emitida/congelada: el ajuste de cuadrillas con impacto sobre el APU se
                    encuentra bloqueado (409 Conflict).
                  </div>
                ) : null}
              </div>
            ) : null}

            <div className={styles.formGrid}>
              <FormField
                label="Nombre de la tarea"
                htmlFor="task-name-input"
                required
                className={styles.formFull}
              >
                <TechnicalInput
                  id="task-name-input"
                  type="text"
                  value={name}
                  onChange={(e) => setName(e.target.value)}
                  placeholder="Ej.: R01 — Estructura de Hormigón Armado"
                  maxLength={200}
                  required
                />
              </FormField>

              <FormField label="Fecha de inicio" htmlFor="task-start-input" required>
                <TechnicalInput
                  id="task-start-input"
                  type="date"
                  mono
                  value={startDate}
                  onChange={(e) => setStartDate(e.target.value)}
                  required
                />
              </FormField>

              <FormField label="Fecha de fin" htmlFor="task-end-input" required>
                <TechnicalInput
                  id="task-end-input"
                  type="date"
                  mono
                  value={endDate}
                  onChange={(e) => setEndDate(e.target.value)}
                  required
                />
              </FormField>

              <FormField
                label="Avance manual (%)"
                htmlFor="task-progress-input"
                hint="Si existen certificados emitidos, prevalece el avance certificado real."
              >
                <NumericInput
                  id="task-progress-input"
                  value={progressStr}
                  onChange={setProgressStr}
                  maxDecimals={2}
                  unit="%"
                  ariaLabel="Avance manual (%)"
                />
              </FormField>

              <FormField
                label="Vínculo con Rubro / Subrubro / Ítem"
                htmlFor="task-budget-link-select"
              >
                <TechnicalSelect
                  id="task-budget-link-select"
                  value={linkValue}
                  onChange={(e) => setLinkValue(e.target.value)}
                >
                  <option value="">Sin vínculo presupuestario (Hito)</option>
                  {budgetLinks.map((opt) => (
                    <option key={`${opt.level}:${opt.entityId}`} value={`${opt.level}:${opt.entityId}`}>
                      [{opt.level === 'CHAPTER' ? 'RUBRO' : opt.level === 'SUBCHAPTER' ? 'SUBRUBRO' : 'ÍTEM'}]{' '}
                      {opt.code} — {opt.name}
                    </option>
                  ))}
                </TechnicalSelect>
              </FormField>
            </div>
          </form>
        ) : (
          <div className={styles.modalBodyStack}>
            <div className={styles.depBuilderGrid}>
              <FormField label="Tarea predecesora" htmlFor="dep-predecessor-select">
                <TechnicalSelect
                  id="dep-predecessor-select"
                  value={newPredId}
                  onChange={(e) => setNewPredId(e.target.value)}
                >
                  <option value="">Seleccionar tarea...</option>
                  {predecessorCandidates.map((t) => (
                    <option key={t.id} value={t.id}>
                      {t.taskCode} — {t.name}
                    </option>
                  ))}
                </TechnicalSelect>
              </FormField>

              <FormField label="Tipo de vínculo" htmlFor="dep-type-select">
                <TechnicalSelect
                  id="dep-type-select"
                  value={newDepType}
                  onChange={(e) => setNewDepType(e.target.value as ScheduleDependencyType)}
                >
                  <option value="FS">{DEP_TYPE_LABELS.FS}</option>
                  <option value="SS">{DEP_TYPE_LABELS.SS}</option>
                  <option value="FF">{DEP_TYPE_LABELS.FF}</option>
                </TechnicalSelect>
              </FormField>

              <FormField label="Espera técnica (días)" htmlFor="dep-lag-input">
                <NumericInput
                  id="dep-lag-input"
                  value={newLagStr}
                  onChange={setNewLagStr}
                  maxDecimals={0}
                  unit="d"
                  ariaLabel="Espera técnica (días)"
                />
              </FormField>

              <div className={styles.depAddBtnWrap}>
                <TechnicalButton
                  variant="secondary"
                  size="md"
                  onClick={handleAddDependencyRow}
                  disabled={busy}
                >
                  Agregar
                </TechnicalButton>
              </div>
            </div>

            {depRows.length === 0 ? (
              <p className={styles.emptyText}>
                Esta tarea no posee predecesoras asignadas (inicia en el Día 0 del proyecto).
              </p>
            ) : (
              <div className={styles.taskTableWrap}>
                <table className={styles.table}>
                  <thead>
                    <tr>
                      <th>Predecesora</th>
                      <th>Tipo</th>
                      <th className={styles.numCell}>Espera (Lag)</th>
                      <th>Origen</th>
                      <th>Acción</th>
                    </tr>
                  </thead>
                  <tbody>
                    {depRows.map((dep) => (
                      <tr key={dep.predecessorTaskId}>
                        <td className={styles.codeCell}>
                          {dep.predecessorTaskCode} — {dep.predecessorTaskName}
                        </td>
                        <td className={styles.codeCell}>{DEP_TYPE_LABELS[dep.dependencyType]}</td>
                        <td className={styles.numCell}>
                          {dep.lagDays > 0 ? `+${dep.lagDays} d` : '0 d'}
                        </td>
                        <td>
                          <StatusBadge
                            label={dep.isManualOverride || !dep.isFromTemplate ? 'MANUAL' : 'CATÁLOGO'}
                            variant={dep.isManualOverride || !dep.isFromTemplate ? 'solid' : 'outline'}
                          />
                        </td>
                        <td>
                          <TechnicalButton
                            variant="danger"
                            size="sm"
                            onClick={() => handleRemoveDependencyRow(dep.predecessorTaskId)}
                            disabled={busy}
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
        )}
      </div>
    </TechnicalModal>
  );
}
