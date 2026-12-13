import { useMemo } from 'react';
import { KpiCard } from '../../components/ui/KpiCard';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalCard } from '../../components/ui/TechnicalCard';
import type { DailyWorkforcePoint, GanttChart } from '../../types/planning';
import styles from './Planning.module.css';

interface WorkforceHistogramViewProps {
  gantt: GanttChart;
}

interface HistogramBarBucket {
  label: string;
  dateRange: string;
  officials: number;
  helpers: number;
  total: number;
}

interface TradePeakRow {
  laborTrade: string;
  peakOfficials: number;
  peakHelpers: number;
  peakTotal: number;
  peakDate: string;
  activeDays: number;
}

function buildBuckets(points: DailyWorkforcePoint[]): HistogramBarBucket[] {
  if (points.length <= 40) {
    return points.map((p) => ({
      label: p.date.slice(5),
      dateRange: p.date,
      officials: p.totalOfficials,
      helpers: p.totalHelpers,
      total: p.totalWorkers,
    }));
  }

  // Group into 5-working-day buckets taking peak headcount in each week for legibility
  const buckets: HistogramBarBucket[] = [];
  for (let i = 0; i < points.length; i += 5) {
    const slice = points.slice(i, i + 5);
    const peakPoint = slice.reduce(
      (best, curr) => (curr.totalWorkers > best.totalWorkers ? curr : best),
      slice[0],
    );
    buckets.push({
      label: `S${Math.floor(i / 5) + 1}`,
      dateRange: `${slice[0].date} → ${slice[slice.length - 1].date}`,
      officials: peakPoint.totalOfficials,
      helpers: peakPoint.totalHelpers,
      total: peakPoint.totalWorkers,
    });
  }

  return buckets;
}

export function WorkforceHistogramView({ gantt }: WorkforceHistogramViewProps) {
  const points = useMemo(
    () => gantt.dailyWorkforceHistogram ?? [],
    [gantt.dailyWorkforceHistogram],
  );

  const { buckets, maxWorkers, tradePeaks } = useMemo(() => {
    const builtBuckets = buildBuckets(points);
    const maxW = builtBuckets.reduce((m, b) => Math.max(m, b.total), 1);

    const byTradeMap = new Map<string, TradePeakRow>();
    for (const p of points) {
      for (const tr of p.byTrade) {
        const current = byTradeMap.get(tr.laborTrade);
        if (!current) {
          byTradeMap.set(tr.laborTrade, {
            laborTrade: tr.laborTrade,
            peakOfficials: tr.officials,
            peakHelpers: tr.helpers,
            peakTotal: tr.totalWorkers,
            peakDate: p.date,
            activeDays: 1,
          });
        } else {
          current.activeDays += 1;
          if (tr.totalWorkers > current.peakTotal) {
            current.peakOfficials = tr.officials;
            current.peakHelpers = tr.helpers;
            current.peakTotal = tr.totalWorkers;
            current.peakDate = p.date;
          }
        }
      }
    }

    const sortedTrades = Array.from(byTradeMap.values()).sort(
      (a, b) => b.peakTotal - a.peakTotal || a.laborTrade.localeCompare(b.laborTrade),
    );

    return { buckets: builtBuckets, maxWorkers: maxW, tradePeaks: sortedTrades };
  }, [points]);

  const peakOfficials = gantt.peakOfficials ?? 0;
  const peakHelpers = gantt.peakHelpers ?? 0;
  const peakTotal = points.reduce((m, p) => Math.max(m, p.totalWorkers), 0);

  if (points.length === 0) {
    return (
      <div className={styles.emptyState}>
        <p className={styles.emptyText}>
          No hay dotación de cuadrillas asignada todavía. Asigne Oficiales y Ayudantes en las
          tareas del cronograma Gantt o autogenere el cronograma en modo Rubros + Ítems para
          visualizar el histograma diario de mano de obra.
        </p>
      </div>
    );
  }

  const paddingLeft = 48;
  const paddingTop = 20;
  const paddingBottom = 38;
  const chartHeight = 200;
  const barWidth = 22;
  const barGap = 8;
  const svgWidth = Math.max(640, paddingLeft + buckets.length * (barWidth + barGap) + 24);
  const svgHeight = paddingTop + chartHeight + paddingBottom;

  return (
    <div className={styles.container}>
      <div className={styles.kpiGrid}>
        <KpiCard
          label="Pico Simultáneo Total"
          value={`${peakTotal} operarios`}
          secondary="Máximo diario en obra"
        />
        <KpiCard
          label="Pico de Oficiales"
          value={`${peakOfficials} Of`}
          secondary="Oficiales en simultáneo"
        />
        <KpiCard
          label="Pico de Ayudantes"
          value={`${peakHelpers} Ay`}
          secondary="Ayudantes en simultáneo"
        />
        <KpiCard
          label="Días Hábiles con Actividad"
          value={`${points.length} días`}
          secondary={`${tradePeaks.length} gremios activos`}
        />
      </div>

      <TechnicalCard
        code="HIST-MO"
        title="Histograma de Mano de Obra Diaria (Oficiales + Ayudantes)"
        headerRight={
          <StatusBadge
            label={points.length > 40 ? 'AGRUPADO SEMANAL · PICO' : 'DETALLE DIARIO HÁBIL'}
            variant="outline"
          />
        }
      >
        <div className={styles.svgScroll}>
          <svg
            className={styles.ganttSvg}
            width={svgWidth}
            height={svgHeight}
            role="img"
            aria-label="Histograma diario de mano de obra apilado en escala de grises"
            data-testid="workforce-histogram-svg"
          >
            {[0, 0.25, 0.5, 0.75, 1].map((ratio) => {
              const y = paddingTop + chartHeight - ratio * chartHeight;
              const tickVal = Math.round(maxWorkers * ratio);
              return (
                <g key={ratio}>
                  <line
                    x1={paddingLeft}
                    y1={y}
                    x2={svgWidth - 16}
                    y2={y}
                    stroke={ratio === 0 ? '#000000' : '#E0E0E0'}
                    strokeWidth={ratio === 0 ? 1.5 : 1}
                  />
                  <text
                    x={paddingLeft - 8}
                    y={y + 4}
                    fontSize={10}
                    textAnchor="end"
                    fill="#333333"
                  >
                    {tickVal}
                  </text>
                </g>
              );
            })}

            <line
              x1={paddingLeft}
              y1={paddingTop}
              x2={paddingLeft}
              y2={paddingTop + chartHeight}
              stroke="#000000"
              strokeWidth={1.5}
            />

            {buckets.map((bucket, idx) => {
              const x = paddingLeft + 10 + idx * (barWidth + barGap);
              const ofHeight = (bucket.officials / maxWorkers) * chartHeight;
              const ayHeight = (bucket.helpers / maxWorkers) * chartHeight;
              const baseY = paddingTop + chartHeight;
              const ofY = baseY - ofHeight;
              const ayY = ofY - ayHeight;

              return (
                <g key={`${bucket.label}-${idx}`} data-testid={`histogram-bar-${idx}`}>
                  {ofHeight > 0 ? (
                    <rect
                      x={x}
                      y={ofY}
                      width={barWidth}
                      height={ofHeight}
                      fill="#111111"
                      stroke="#000000"
                      strokeWidth={0.75}
                    />
                  ) : null}
                  {ayHeight > 0 ? (
                    <rect
                      x={x}
                      y={ayY}
                      width={barWidth}
                      height={ayHeight}
                      fill="#999999"
                      stroke="#111111"
                      strokeWidth={0.75}
                    />
                  ) : null}
                  <text
                    x={x + barWidth / 2}
                    y={ayY - 4}
                    fontSize={9}
                    textAnchor="middle"
                    fill="#000000"
                  >
                    {bucket.total}
                  </text>
                  <text
                    x={x + barWidth / 2}
                    y={baseY + 14}
                    fontSize={9}
                    textAnchor="middle"
                    fill="#333333"
                  >
                    {bucket.label}
                  </text>
                </g>
              );
            })}
          </svg>
        </div>

        <div className={styles.legendRow}>
          <span className={styles.legendItem}>
            <svg width={18} height={12} aria-hidden="true">
              <rect x={1} y={1} width={16} height={10} fill="#111111" stroke="#000000" />
            </svg>
            Oficiales (#111111)
          </span>
          <span className={styles.legendItem}>
            <svg width={18} height={12} aria-hidden="true">
              <rect x={1} y={1} width={16} height={10} fill="#999999" stroke="#111111" />
            </svg>
            Ayudantes (#999999)
          </span>
        </div>
      </TechnicalCard>

      <TechnicalCard code="HIST-TRADES" title="Dotación Pico por Gremio (Tareas Simultáneas)">
        <div className={styles.taskTableWrap}>
          <table className={styles.table}>
            <thead>
              <tr>
                <th>Gremio (LaborTrade)</th>
                <th className={styles.numCell}>Pico Oficiales</th>
                <th className={styles.numCell}>Pico Ayudantes</th>
                <th className={styles.numCell}>Total Pico</th>
                <th>Fecha Pico</th>
                <th className={styles.numCell}>Días Activos</th>
              </tr>
            </thead>
            <tbody>
              {tradePeaks.map((row) => (
                <tr key={row.laborTrade}>
                  <td className={styles.codeCell}>{row.laborTrade}</td>
                  <td className={styles.numCell}>{row.peakOfficials} Of</td>
                  <td className={styles.numCell}>{row.peakHelpers} Ay</td>
                  <td className={styles.numCell}>{row.peakTotal}</td>
                  <td className={styles.codeCell}>{row.peakDate}</td>
                  <td className={styles.numCell}>{row.activeDays} d</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </TechnicalCard>
    </div>
  );
}
