import { useMemo } from 'react';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCard } from '../../components/ui/TechnicalCard';
import type {
  GanttChart,
  GanttDetailLevel,
  ScheduleDependencyType,
  ScheduleTask,
} from '../../types/planning';
import { formatNumber } from '../../utils/formatters';
import styles from './Planning.module.css';

interface GanttChartViewProps {
  gantt: GanttChart;
  detailLevel: GanttDetailLevel;
  expandedChapterIds: ReadonlySet<string>;
  onToggleChapter: (chapterTaskId: string) => void;
  onEditTask: (task: ScheduleTask) => void;
  onDeleteTask: (task: ScheduleTask) => void;
  onOpenNewTask: () => void;
  onOpenAutoGenerate: () => void;
}

function parseUtcDayNumber(isoDate: string): number {
  const [y, m, d] = isoDate.split('-').map(Number);
  return Math.floor(Date.UTC(y, m - 1, d) / 86_400_000);
}

function utcDayNumberToIso(dayNumber: number): string {
  const dt = new Date(dayNumber * 86_400_000);
  const y = dt.getUTCFullYear();
  const m = String(dt.getUTCMonth() + 1).padStart(2, '0');
  const d = String(dt.getUTCDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function utcDayOfWeek(dayNumber: number): number {
  return new Date(dayNumber * 86_400_000).getUTCDay(); // 0 = Sun, 6 = Sat
}

function buildMonthColumns(
  startIso: string,
  endIso: string,
): {
  periodCode: string;
  startDay: number;
  endDay: number;
}[] {
  const [sy, sm] = startIso.split('-').map(Number);
  const [ey, em] = endIso.split('-').map(Number);
  const minDay = parseUtcDayNumber(startIso);
  const maxDay = parseUtcDayNumber(endIso);

  const cols: { periodCode: string; startDay: number; endDay: number }[] = [];
  let y = sy;
  let m = sm;

  while (y < ey || (y === ey && m <= em)) {
    const monthStart = Math.floor(Date.UTC(y, m - 1, 1) / 86_400_000);
    const monthEnd = Math.floor(Date.UTC(y, m, 0) / 86_400_000);
    cols.push({
      periodCode: `${String(y).padStart(4, '0')}-${String(m).padStart(2, '0')}`,
      startDay: Math.max(monthStart, minDay),
      endDay: Math.min(monthEnd, maxDay),
    });
    m += 1;
    if (m > 12) {
      m = 1;
      y += 1;
    }
  }

  return cols;
}

function formatCrewLabel(task: ScheduleTask): string {
  const ofCount = task.assignedOfficials ?? 0;
  const ayCount = task.assignedHelpers ?? 0;
  if (ofCount === 0 && ayCount === 0) {
    return '—';
  }
  return `${ofCount} Of · ${ayCount} Ay`;
}

function formatDependenciesSummary(task: ScheduleTask): string {
  if (task.dependencies && task.dependencies.length > 0) {
    return task.dependencies
      .map((d) => `${d.predecessorTaskCode} ${d.dependencyType}${d.lagDays > 0 ? `+${d.lagDays}d` : ''}`)
      .join(', ');
  }
  return task.predecessorTaskCode ?? '—';
}

interface VisibleRow {
  task: ScheduleTask;
  isSummary: boolean;
  isChild: boolean;
  childCount: number;
  isExpanded: boolean;
}

export function GanttChartView({
  gantt,
  detailLevel,
  expandedChapterIds,
  onToggleChapter,
  onEditTask,
  onDeleteTask,
  onOpenNewTask,
  onOpenAutoGenerate,
}: GanttChartViewProps) {
  const visibleRows = useMemo<VisibleRow[]>(() => {
    const childrenByParent = new Map<string, ScheduleTask[]>();
    const topLevel: ScheduleTask[] = [];

    for (const task of gantt.tasks) {
      if (task.parentSummaryTaskId) {
        const list = childrenByParent.get(task.parentSummaryTaskId) ?? [];
        list.push(task);
        childrenByParent.set(task.parentSummaryTaskId, list);
      } else {
        topLevel.push(task);
      }
    }

    const rows: VisibleRow[] = [];
    for (const parent of topLevel) {
      const children = childrenByParent.get(parent.id) ?? [];
      const isSummary = parent.taskLevel === 'CHAPTER_SUMMARY' || children.length > 0;
      const isExpanded = detailLevel === 'ITEMS' || expandedChapterIds.has(parent.id);

      rows.push({
        task: parent,
        isSummary,
        isChild: false,
        childCount: children.length,
        isExpanded,
      });

      if (children.length > 0 && isExpanded) {
        for (const child of children) {
          rows.push({
            task: child,
            isSummary: false,
            isChild: true,
            childCount: 0,
            isExpanded: false,
          });
        }
      }
    }

    return rows;
  }, [gantt.tasks, detailLevel, expandedChapterIds]);

  const geometry = useMemo(() => {
    if (!gantt.projectStartDate || !gantt.projectEndDate || visibleRows.length === 0) {
      return null;
    }

    const minDay = parseUtcDayNumber(gantt.projectStartDate);
    const maxDay = parseUtcDayNumber(gantt.projectEndDate);
    const totalDays = Math.max(1, maxDay - minDay + 1);

    const leftLabelWidth = 288;
    const dayWidth = totalDays <= 90 ? Math.max(7, Math.floor(720 / totalDays)) : 6;
    const timelineWidth = Math.max(640, totalDays * dayWidth);
    const svgWidth = leftLabelWidth + timelineWidth + 76;
    const headerHeight = 36;
    const rowHeight = 38;
    const svgHeight = headerHeight + visibleRows.length * rowHeight + 16;

    const dayToX = (dayNum: number) =>
      leftLabelWidth + ((dayNum - minDay) / totalDays) * timelineWidth;
    const singleDayPx = timelineWidth / totalDays;

    const months = buildMonthColumns(gantt.projectStartDate, gantt.projectEndDate).map((col) => ({
      periodCode: col.periodCode,
      x: dayToX(col.startDay),
      width: Math.max(24, ((col.endDay - col.startDay + 1) / totalDays) * timelineWidth),
    }));

    const includeSaturdays = Boolean(gantt.includeSaturdays);
    const holidaySet = new Set((gantt.holidays ?? []).map((h) => h.holidayDate));
    const nonWorkingBands: { day: number; x: number; width: number; isHoliday: boolean }[] = [];

    for (let d = minDay; d <= maxDay; d += 1) {
      const dow = utcDayOfWeek(d);
      const iso = utcDayNumberToIso(d);
      const isHoliday = holidaySet.has(iso);
      const isWeekendOff = dow === 0 || (!includeSaturdays && dow === 6);
      if (isWeekendOff || isHoliday) {
        nonWorkingBands.push({
          day: d,
          x: dayToX(d),
          width: Math.max(2, singleDayPx),
          isHoliday,
        });
      }
    }

    const bars = visibleRows.map((row, idx) => {
      const startD = parseUtcDayNumber(row.task.startDate);
      const endD = parseUtcDayNumber(row.task.endDate);
      const x = dayToX(startD);
      const width = Math.max(10, ((endD - startD + 1) / totalDays) * timelineWidth);
      const y = headerHeight + idx * rowHeight + 8;
      const height = row.isSummary ? 12 : 22;
      const progressWidth = Math.round(
        (width * Math.min(100, Math.max(0, row.task.effectiveProgressPercent))) / 100,
      );
      return { row, idx, x, y, width, height, progressWidth };
    });

    const barById = new Map(bars.map((b) => [b.row.task.id, b]));
    const connectors: {
      id: string;
      points: string;
      arrowPoints: string;
      lagLabel: string | null;
      lagX: number;
      lagY: number;
      depType: ScheduleDependencyType;
    }[] = [];

    for (const target of bars) {
      const task = target.row.task;
      const depList =
        task.dependencies && task.dependencies.length > 0
          ? task.dependencies.map((d) => ({
              id: d.id,
              predId: d.predecessorTaskId,
              depType: d.dependencyType,
              lagDays: d.lagDays,
            }))
          : task.predecessorTaskId
            ? [
                {
                  id: `${task.predecessorTaskId}-${task.id}`,
                  predId: task.predecessorTaskId,
                  depType: 'FS' as ScheduleDependencyType,
                  lagDays: 0,
                },
              ]
            : [];

      for (const dep of depList) {
        const pred = barById.get(dep.predId);
        if (!pred) continue;

        const y1 = pred.y + pred.height / 2;
        const y2 = target.y + target.height / 2;
        let x1 = pred.x + pred.width;
        let x2 = target.x;

        if (dep.depType === 'SS') {
          x1 = pred.x;
          x2 = target.x;
        } else if (dep.depType === 'FF') {
          x1 = pred.x + pred.width;
          x2 = target.x + target.width;
        }

        const midY = (y1 + y2) / 2;
        let points: string;
        let lagX: number;
        let lagY: number;

        if (dep.depType === 'SS') {
          const leftChannel = Math.min(x1, x2) - 10;
          points = `${x1},${y1} ${leftChannel},${y1} ${leftChannel},${y2} ${x2},${y2}`;
          lagX = leftChannel + 2;
          lagY = midY;
        } else if (dep.depType === 'FF') {
          const rightChannel = Math.max(x1, x2) + 10;
          points = `${x1},${y1} ${rightChannel},${y1} ${rightChannel},${y2} ${x2},${y2}`;
          lagX = rightChannel + 2;
          lagY = midY;
        } else if (x2 >= x1 + 10) {
          const midX = x1 + Math.min(12, Math.max(6, (x2 - x1) / 2));
          points = `${x1},${y1} ${midX},${y1} ${midX},${y2} ${x2},${y2}`;
          lagX = midX + 3;
          lagY = midY;
        } else {
          points = `${x1},${y1} ${x1 + 10},${y1} ${x1 + 10},${midY} ${x2 - 10},${midY} ${x2 - 10},${y2} ${x2},${y2}`;
          lagX = (x1 + x2) / 2;
          lagY = midY - 4;
        }

        const arrowPoints =
          dep.depType === 'FF'
            ? `${x2},${y2} ${x2 + 5},${y2 - 3} ${x2 + 5},${y2 + 3}`
            : `${x2},${y2} ${x2 - 5},${y2 - 3} ${x2 - 5},${y2 + 3}`;

        connectors.push({
          id: `${dep.id}-${dep.predId}-${task.id}`,
          points,
          arrowPoints,
          lagLabel: dep.lagDays > 0 ? `+${dep.lagDays}d` : null,
          lagX,
          lagY,
          depType: dep.depType,
        });
      }
    }

    return {
      leftLabelWidth,
      svgWidth,
      svgHeight,
      headerHeight,
      rowHeight,
      months,
      nonWorkingBands,
      bars,
      connectors,
    };
  }, [gantt, visibleRows]);

  if (gantt.tasks.length === 0) {
    return (
      <div className={styles.emptyState}>
        <p className={styles.emptyText}>
          No hay tareas registradas en el cronograma de esta versión. Puede autogenerar un
          cronograma constructivo (Rubros + Ítems con cuadrillas y precedencias) o crear tareas
          manualmente.
        </p>
        <div className={styles.actionsRow}>
          <TechnicalButton variant="primary" size="md" onClick={onOpenAutoGenerate}>
            Autogenerar desde Presupuesto
          </TechnicalButton>
          <TechnicalButton variant="secondary" size="md" onClick={onOpenNewTask}>
            Nueva Tarea Manual
          </TechnicalButton>
        </div>
      </div>
    );
  }

  return (
    <div className={styles.container}>
      <TechnicalCard
        code="GANTT-CPM"
        title="Diagrama Gantt Técnico 90° (Ruta Crítica, Cuadrillas y Precedencias)"
        headerRight={
          <div className={styles.actionsRow}>
            <StatusBadge
              label={gantt.includeSaturdays ? 'LUN–SÁB · 8H' : 'LUN–VIE · 8H'}
              variant="outline"
            />
            <StatusBadge label={`${visibleRows.length} / ${gantt.tasks.length} FILAS`} variant="outline" />
          </div>
        }
      >
        {geometry ? (
          <div className={styles.svgScroll}>
            <svg
              className={styles.ganttSvg}
              width={geometry.svgWidth}
              height={geometry.svgHeight}
              role="img"
              aria-label="Diagrama Gantt técnico con Ruta Crítica CPM"
              data-testid="gantt-svg"
            >
              <defs>
                <pattern
                  id="critical-hatch"
                  width="6"
                  height="6"
                  patternUnits="userSpaceOnUse"
                  patternTransform="rotate(45)"
                >
                  <rect width="6" height="6" fill="#E5E5E5" />
                  <line x1="0" y1="0" x2="0" y2="6" stroke="#333333" strokeWidth="1.5" />
                </pattern>
              </defs>

              {geometry.nonWorkingBands.map((band) => (
                <rect
                  key={`off-${band.day}`}
                  data-testid={band.isHoliday ? 'gantt-holiday-band' : 'gantt-weekend-band'}
                  x={band.x}
                  y={geometry.headerHeight}
                  width={band.width}
                  height={geometry.svgHeight - geometry.headerHeight}
                  fill={band.isHoliday ? '#EAEAEA' : '#F4F4F4'}
                />
              ))}

              <rect
                x={0}
                y={0}
                width={geometry.svgWidth}
                height={geometry.headerHeight}
                fill="#F4F4F4"
                stroke="#000000"
                strokeWidth={1}
              />
              <text x={10} y={22} fontSize={11} fontWeight={700} fill="#000000">
                CÓDIGO · RUBRO / ÍTEM · CUADRILLA
              </text>

              {geometry.months.map((m) => (
                <g key={m.periodCode}>
                  <line
                    x1={m.x}
                    y1={0}
                    x2={m.x}
                    y2={geometry.svgHeight}
                    stroke="#CCCCCC"
                    strokeWidth={1}
                  />
                  <text x={m.x + 6} y={22} fontSize={11} fontWeight={600} fill="#111111">
                    {m.periodCode}
                  </text>
                </g>
              ))}

              <line
                x1={geometry.leftLabelWidth}
                y1={0}
                x2={geometry.leftLabelWidth}
                y2={geometry.svgHeight}
                stroke="#000000"
                strokeWidth={1.5}
              />

              {geometry.bars.map((b) => {
                const { task, isSummary, isChild } = b.row;
                const rowTop = geometry.headerHeight + b.idx * geometry.rowHeight;
                const indent = isChild ? 16 : 8;
                const prefix = isSummary ? (b.row.isExpanded ? '▾ ' : '▸ ') : '';
                const maxNameLen = isChild ? 20 : 22;
                const shortName =
                  task.name.length > maxNameLen ? `${task.name.slice(0, maxNameLen - 1)}…` : task.name;
                const isCritical = Boolean(task.isCritical);
                const schedDays =
                  task.scheduledDurationDays && task.scheduledDurationDays > 0
                    ? task.scheduledDurationDays
                    : task.durationDays;

                return (
                  <g key={task.id}>
                    <line
                      x1={0}
                      y1={rowTop + geometry.rowHeight}
                      x2={geometry.svgWidth}
                      y2={rowTop + geometry.rowHeight}
                      stroke="#E0E0E0"
                      strokeWidth={1}
                    />
                    <text
                      x={indent}
                      y={rowTop + 23}
                      fontSize={11}
                      fontWeight={isSummary ? 700 : 500}
                      fill="#000000"
                    >
                      {prefix}
                      {task.taskCode} · {shortName}
                    </text>

                    {isSummary ? (
                      <g data-testid={`gantt-bar-${task.taskCode}`} data-summary="true">
                        <rect x={b.x} y={b.y + 2} width={b.width} height={7} fill="#111111" />
                        <rect x={b.x} y={b.y + 9} width={3} height={6} fill="#111111" />
                        <rect
                          x={Math.max(b.x, b.x + b.width - 3)}
                          y={b.y + 9}
                          width={3}
                          height={6}
                          fill="#111111"
                        />
                      </g>
                    ) : (
                      <>
                        <rect
                          data-testid={`gantt-bar-${task.taskCode}`}
                          data-critical={isCritical ? 'true' : 'false'}
                          x={b.x}
                          y={b.y}
                          width={b.width}
                          height={b.height}
                          fill={isCritical ? 'url(#critical-hatch)' : '#CCCCCC'}
                          stroke={isCritical ? '#000000' : '#666666'}
                          strokeWidth={isCritical ? 2 : 1}
                        />
                        {b.progressWidth > 0 ? (
                          <rect
                            data-testid={`gantt-progress-${task.taskCode}`}
                            x={b.x}
                            y={b.y}
                            width={b.progressWidth}
                            height={b.height}
                            fill={isCritical ? '#111111' : '#333333'}
                          />
                        ) : null}
                      </>
                    )}

                    <text x={b.x + b.width + 6} y={b.y + 14} fontSize={10} fill="#111111">
                      {schedDays}d{isCritical ? ' [CRÍTICA]' : ''}
                    </text>
                  </g>
                );
              })}

              {geometry.connectors.map((c) => (
                <g key={c.id} data-testid={`gantt-connector-${c.depType}`}>
                  <polyline
                    points={c.points}
                    fill="none"
                    stroke="#111111"
                    strokeWidth={1.25}
                  />
                  <polygon points={c.arrowPoints} fill="#111111" />
                  {c.lagLabel ? (
                    <g>
                      <rect
                        x={c.lagX}
                        y={c.lagY - 9}
                        width={28}
                        height={14}
                        fill="#FFFFFF"
                        stroke="#111111"
                        strokeWidth={0.75}
                      />
                      <text x={c.lagX + 3} y={c.lagY + 1} fontSize={9} fontWeight={700} fill="#000000">
                        {c.lagLabel}
                      </text>
                    </g>
                  ) : null}
                </g>
              ))}
            </svg>
          </div>
        ) : null}

        <div className={styles.legendRow}>
          <span className={styles.legendItem}>
            <svg width={22} height={12} aria-hidden="true">
              <rect x={1} y={2} width={20} height={5} fill="#111111" />
              <rect x={1} y={7} width={3} height={4} fill="#111111" />
              <rect x={18} y={7} width={3} height={4} fill="#111111" />
            </svg>
            Rubro Resumen (Desplegable)
          </span>
          <span className={styles.legendItem}>
            <svg width={20} height={12} aria-hidden="true">
              <rect x={1} y={1} width={18} height={10} fill="#CCCCCC" stroke="#666666" />
            </svg>
            Tarea Normal
          </span>
          <span className={styles.legendItem}>
            <svg width={20} height={12} aria-hidden="true">
              <rect
                x={1}
                y={1}
                width={18}
                height={10}
                fill="#E5E5E5"
                stroke="#000000"
                strokeWidth={2}
              />
              <line x1={4} y1={11} x2={12} y2={1} stroke="#333333" strokeWidth={1.2} />
              <line x1={10} y1={11} x2={18} y2={1} stroke="#333333" strokeWidth={1.2} />
            </svg>
            Ruta Crítica (CPM = 0 d)
          </span>
          <span className={styles.legendItem}>
            <svg width={20} height={12} aria-hidden="true">
              <rect x={1} y={1} width={18} height={10} fill="#F4F4F4" stroke="#CCCCCC" />
            </svg>
            Días No Laborables / Feriados
          </span>
        </div>
      </TechnicalCard>

      <TechnicalCard
        code="GANTT-WBS"
        title="Estructura Jerárquica: Rubros, Cuadrillas, Holguras y Precedencias"
      >
        <div className={styles.taskTableWrap}>
          <table className={styles.table}>
            <thead>
              <tr>
                <th>Código</th>
                <th>Rubro / Ítem</th>
                <th>Cuadrilla</th>
                <th className={styles.numCell}>Duración</th>
                <th className={styles.numCell}>Redondeo</th>
                <th className={styles.numCell}>Holgura CPM</th>
                <th>Precedencias</th>
                <th>Inicio / Fin</th>
                <th>Acciones</th>
              </tr>
            </thead>
            <tbody>
              {visibleRows.map((row) => {
                const { task, isSummary, isChild, childCount, isExpanded } = row;
                const schedDays =
                  task.scheduledDurationDays && task.scheduledDurationDays > 0
                    ? task.scheduledDurationDays
                    : task.durationDays;
                const remainder = task.roundingRemainderDays ?? 0;
                const totalFloat = task.totalFloatDays ?? 0;
                const isCritical = Boolean(task.isCritical);

                return (
                  <tr
                    key={task.id}
                    className={isSummary ? styles.summaryRow : isChild ? styles.childRow : undefined}
                  >
                    <td className={styles.codeCell}>{task.taskCode}</td>
                    <td>
                      <div className={isChild ? styles.childNameWrap : styles.summaryNameWrap}>
                        {isSummary && childCount > 0 ? (
                          <TechnicalButton
                            variant="ghost"
                            size="sm"
                            aria-expanded={isExpanded}
                            aria-label={`${isExpanded ? 'Colapsar' : 'Expandir'} ${task.name}`}
                            onClick={() => onToggleChapter(task.id)}
                          >
                            {isExpanded ? '▾' : '▸'}
                          </TechnicalButton>
                        ) : null}
                        <span className={isSummary ? styles.summaryNameText : undefined}>
                          {task.name}
                        </span>
                        {isSummary && childCount > 0 ? (
                          <StatusBadge label={`${childCount} ÍTEMS`} variant="subtle" />
                        ) : null}
                      </div>
                    </td>
                    <td className={styles.codeCell}>
                      <div className={styles.inlineMeta}>
                        <span>{formatCrewLabel(task)}</span>
                        {task.isCrewImbalanced ? (
                          <StatusBadge label="DESBALANCE" variant="solid" />
                        ) : null}
                        {task.isOverSaturated ? (
                          <StatusBadge label="SATURACIÓN" variant="outline" />
                        ) : null}
                      </div>
                    </td>
                    <td className={styles.numCell}>{schedDays} d</td>
                    <td className={styles.numCell}>
                      {remainder > 0 ? `+${formatNumber(remainder)} d` : '0,00 d'}
                    </td>
                    <td className={styles.numCell}>
                      <div className={styles.floatCell}>
                        <span>{totalFloat} d</span>
                        {isCritical ? <StatusBadge label="CRÍTICA" variant="solid" /> : null}
                      </div>
                    </td>
                    <td className={styles.codeCell}>{formatDependenciesSummary(task)}</td>
                    <td className={styles.codeCell}>
                      {task.startDate} → {task.endDate}
                    </td>
                    <td>
                      <div className={styles.actionsRow}>
                        <TechnicalButton
                          variant="secondary"
                          size="sm"
                          onClick={() => onEditTask(task)}
                        >
                          Cuadrilla / Editar
                        </TechnicalButton>
                        <TechnicalButton
                          variant="danger"
                          size="sm"
                          onClick={() => onDeleteTask(task)}
                        >
                          Eliminar
                        </TechnicalButton>
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      </TechnicalCard>
    </div>
  );
}
