import { useMemo } from 'react';
import { FormField } from '../../components/ui/FormField';
import { KpiCard } from '../../components/ui/KpiCard';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalCard } from '../../components/ui/TechnicalCard';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import type {
  CurveCurrencyMode,
  CurveIndexType,
  InvestmentCurve,
} from '../../types/planning';
import { formatMoney, formatNumber } from '../../utils/formatters';
import styles from './Planning.module.css';

interface InvestmentCurveViewProps {
  curve: InvestmentCurve;
  currencyMode: CurveCurrencyMode;
  indexType: CurveIndexType;
  basePeriod: string;
  onCurrencyChange: (mode: CurveCurrencyMode) => void;
  onIndexTypeChange: (idx: CurveIndexType) => void;
  onBasePeriodChange: (period: string) => void;
}

function fmtCompact(value: number): string {
  if (Math.abs(value) >= 1_000_000) {
    return `${formatNumber(value / 1_000_000, 1)}M`;
  }
  if (Math.abs(value) >= 1_000) {
    return `${formatNumber(value / 1_000, 0)}k`;
  }
  return formatNumber(value, 0);
}

export function InvestmentCurveView({
  curve,
  currencyMode,
  indexType,
  basePeriod,
  onCurrencyChange,
  onIndexTypeChange,
  onBasePeriodChange,
}: InvestmentCurveViewProps) {
  const chartGeom = useMemo(() => {
    const pts = curve.points;
    if (pts.length === 0) return null;

    const padLeft = 78;
    const padRight = 32;
    const padTop = 24;
    const padBottom = 46;
    const plotWidth = Math.max(960, pts.length * 120);
    const plotHeight = 300;
    const svgWidth = padLeft + plotWidth + padRight;
    const svgHeight = padTop + plotHeight + padBottom;

    const maxVal = Math.max(
      1,
      ...pts.flatMap((p) => [
        p.plannedCumulative,
        p.plannedAdjustedCumulative,
        p.certifiedCumulative,
        p.actualPaidCumulative,
        p.plannedMonthly,
      ]),
    );

    const stepX = plotWidth / pts.length;
    const xCenter = (i: number) => padLeft + stepX * i + stepX / 2;
    const yScale = (val: number) => padTop + plotHeight - (val / maxVal) * plotHeight;

    const yTicks = [0, 0.25, 0.5, 0.75, 1].map((ratio) => ({
      value: maxVal * ratio,
      y: yScale(maxVal * ratio),
    }));

    const plannedLine = pts.map((p, i) => `${xCenter(i)},${yScale(p.plannedCumulative)}`).join(' ');
    const adjustedLine = pts
      .map((p, i) => `${xCenter(i)},${yScale(p.plannedAdjustedCumulative)}`)
      .join(' ');
    const certifiedLine = pts
      .map((p, i) => `${xCenter(i)},${yScale(p.certifiedCumulative)}`)
      .join(' ');
    const actualPoints = pts.map((p, i) => ({
      periodCode: p.periodCode,
      x: xCenter(i),
      y: yScale(p.actualPaidCumulative),
    }));
    const actualLine = actualPoints.map((pt) => `${pt.x},${pt.y}`).join(' ');

    const barWidth = Math.min(54, Math.max(20, stepX * 0.28));
    const bars = pts.map((p, i) => {
      const y = yScale(p.plannedMonthly);
      return {
        periodCode: p.periodCode,
        x: xCenter(i) - barWidth / 2,
        y,
        width: barWidth,
        height: Math.max(0, padTop + plotHeight - y),
        labelX: xCenter(i),
      };
    });

    return {
      padLeft,
      padTop,
      plotWidth,
      plotHeight,
      svgWidth,
      svgHeight,
      yTicks,
      plannedLine,
      adjustedLine,
      certifiedLine,
      actualLine,
      actualPoints,
      bars,
    };
  }, [curve]);

  const totalPlannedMonthly = curve.points.reduce((acc, p) => acc + p.plannedMonthly, 0);
  const totalAdjustedMonthly = curve.points.reduce((acc, p) => acc + p.plannedAdjustedMonthly, 0);
  const totalCertifiedMonthly = curve.points.reduce((acc, p) => acc + p.certifiedMonthly, 0);
  const totalActualMonthly = curve.points.reduce((acc, p) => acc + p.actualPaidMonthly, 0);

  return (
    <div className={styles.container}>
      <TechnicalCard
        code="CURVE-CTRL"
        title="Parámetros de Curva de Inversión (Curva S)"
        headerRight={
          <StatusBadge
            label={`TC ${formatNumber(curve.appliedExchangeRateValue)} · ${curve.appliedExchangeRateDate}`}
            variant="outline"
          />
        }
      >
        <div className={styles.curveControls}>
          <FormField label="Moneda de análisis" htmlFor="curve-currency-select" className={styles.fieldWrap}>
            <TechnicalSelect
              id="curve-currency-select"
              value={currencyMode}
              onChange={(e) => onCurrencyChange(e.target.value as CurveCurrencyMode)}
            >
              <option value="BASE">Moneda Base (Local)</option>
              <option value="SECONDARY">Moneda Secundaria (Extranjera)</option>
            </TechnicalSelect>
          </FormField>

          <FormField label="Índice de reexpresión" htmlFor="curve-index-select" className={styles.fieldWrap}>
            <TechnicalSelect
              id="curve-index-select"
              value={indexType}
              onChange={(e) => onIndexTypeChange(e.target.value as CurveIndexType)}
            >
              <option value="NONE">Sin ajuste inflacionario</option>
              <option value="IPC">Ajuste por IPC</option>
              <option value="ICC">Ajuste por ICC (Construcción)</option>
            </TechnicalSelect>
          </FormField>

          {indexType !== 'NONE' ? (
            <FormField
              label="Período base (YYYY-MM)"
              htmlFor="curve-base-period-input"
              className={styles.versionWrap}
            >
              <TechnicalInput
                id="curve-base-period-input"
                type="text"
                mono
                value={basePeriod}
                onChange={(e) => onBasePeriodChange(e.target.value)}
                placeholder={curve.baseIndexPeriodCode ?? '2026-01'}
              />
            </FormField>
          ) : null}
        </div>
      </TechnicalCard>

      <div className={styles.kpiGrid}>
        <KpiCard
          label={`Presupuesto Directo (${curve.currencyCode})`}
          value={formatMoney(curve.budgetDirectTotal, curve.currencyCode)}
          secondary={`Sin programar: ${formatMoney(curve.unscheduledBudgetAmount, curve.currencyCode)}`}
        />
        <KpiCard
          label={`Planificado Ajustado (${curve.indexType})`}
          value={formatMoney(curve.plannedAdjustedTotal, curve.currencyCode)}
          secondary={`Base ${formatMoney(curve.scheduledPlannedTotal, curve.currencyCode)} · ${curve.points.length} meses`}
          emphasis
        />
        <KpiCard
          label="Certificado Acumulado"
          value={formatMoney(curve.certifiedTotal, curve.currencyCode)}
          secondary="Certificados emitidos"
        />
        <KpiCard
          label="Efectivamente Abonado"
          value={formatMoney(curve.actualPaidTotal, curve.currencyCode)}
          secondary="Pagos reales registrados"
        />
      </div>

      {curve.points.length === 0 ? (
        <div className={styles.emptyState}>
          <p className={styles.emptyText}>
            No existen períodos con tareas programadas, certificados emitidos ni pagos reales para
            construir la Curva de Inversión.
          </p>
        </div>
      ) : (
        <>
          <TechnicalCard
            code="CURVE-SVG"
            title={`Curva de Inversión S · ${curve.currencyCode} · Índice ${curve.indexType}`}
            headerRight={<StatusBadge label="MONOCROMÁTICO · 90°" variant="solid" />}
          >
            {chartGeom ? (
              <div className={styles.svgScroll}>
                <svg
                  className={styles.curveSvg}
                  viewBox={`0 0 ${chartGeom.svgWidth} ${chartGeom.svgHeight}`}
                  preserveAspectRatio="xMidYMid meet"
                  role="img"
                  aria-label="Gráfico técnico de Curva de Inversión S"
                  data-testid="investment-curve-svg"
                >
                  {chartGeom.yTicks.map((tick, idx) => (
                    <g key={idx}>
                      <line
                        x1={chartGeom.padLeft}
                        y1={tick.y}
                        x2={chartGeom.padLeft + chartGeom.plotWidth}
                        y2={tick.y}
                        stroke={idx === 0 ? '#000000' : '#CCCCCC'}
                        strokeWidth={idx === 0 ? 1.5 : 1}
                      />
                      <text
                        x={chartGeom.padLeft - 8}
                        y={tick.y + 4}
                        textAnchor="end"
                        fontSize={10}
                        fill="#333333"
                      >
                        {fmtCompact(tick.value)}
                      </text>
                    </g>
                  ))}

                  <line
                    x1={chartGeom.padLeft}
                    y1={chartGeom.padTop}
                    x2={chartGeom.padLeft}
                    y2={chartGeom.padTop + chartGeom.plotHeight}
                    stroke="#000000"
                    strokeWidth={1.5}
                  />

                  {chartGeom.bars.map((bar) => (
                    <g key={bar.periodCode}>
                      <rect
                        x={bar.x}
                        y={bar.y}
                        width={bar.width}
                        height={bar.height}
                        fill="#E0E0E0"
                        stroke="#666666"
                        strokeWidth={1}
                      />
                      <text
                        x={bar.labelX}
                        y={chartGeom.padTop + chartGeom.plotHeight + 18}
                        textAnchor="middle"
                        fontSize={10}
                        fill="#000000"
                      >
                        {bar.periodCode}
                      </text>
                    </g>
                  ))}

                  <polyline
                    data-testid="curve-line-planned"
                    points={chartGeom.plannedLine}
                    fill="none"
                    stroke="#000000"
                    strokeWidth={2.5}
                  />

                  <polyline
                    data-testid="curve-line-adjusted"
                    points={chartGeom.adjustedLine}
                    fill="none"
                    stroke="#444444"
                    strokeWidth={2}
                    strokeDasharray="8 4"
                  />

                  <polyline
                    data-testid="curve-line-certified"
                    points={chartGeom.certifiedLine}
                    fill="none"
                    stroke="#111111"
                    strokeWidth={2.5}
                    strokeDasharray="2 4"
                  />

                  <polyline
                    data-testid="curve-line-actual"
                    points={chartGeom.actualLine}
                    fill="none"
                    stroke="#333333"
                    strokeWidth={1.5}
                  />
                  {chartGeom.actualPoints.map((pt) => (
                    <rect
                      key={pt.periodCode}
                      x={pt.x - 4}
                      y={pt.y - 4}
                      width={8}
                      height={8}
                      fill="#FFFFFF"
                      stroke="#000000"
                      strokeWidth={1.5}
                    />
                  ))}
                </svg>
              </div>
            ) : null}

            <div className={styles.legendRow}>
              <span className={styles.legendItem}>
                <svg width={26} height={12} aria-hidden="true">
                  <rect x={4} y={2} width={18} height={8} fill="#E0E0E0" stroke="#666666" />
                </svg>
                Planificado Mensual (Barras)
              </span>
              <span className={styles.legendItem}>
                <svg width={26} height={12} aria-hidden="true">
                  <line x1={0} y1={6} x2={26} y2={6} stroke="#000000" strokeWidth={2.5} />
                </svg>
                Curva S Planificada
              </span>
              <span className={styles.legendItem}>
                <svg width={26} height={12} aria-hidden="true">
                  <line
                    x1={0}
                    y1={6}
                    x2={26}
                    y2={6}
                    stroke="#444444"
                    strokeWidth={2}
                    strokeDasharray="6 3"
                  />
                </svg>
                Planificada Ajustada ({curve.indexType})
              </span>
              <span className={styles.legendItem}>
                <svg width={26} height={12} aria-hidden="true">
                  <line
                    x1={0}
                    y1={6}
                    x2={26}
                    y2={6}
                    stroke="#111111"
                    strokeWidth={2.5}
                    strokeDasharray="2 3"
                  />
                </svg>
                Certificada Acumulada
              </span>
              <span className={styles.legendItem}>
                <svg width={26} height={12} aria-hidden="true">
                  <line x1={0} y1={6} x2={26} y2={6} stroke="#333333" strokeWidth={1.5} />
                  <rect x={9} y={2} width={8} height={8} fill="#FFFFFF" stroke="#000000" strokeWidth={1.5} />
                </svg>
                Efectivamente Abonada
              </span>
            </div>
          </TechnicalCard>

          <TechnicalCard code="CURVE-TBL" title="Serie Mensual Exacta de Inversión y Desvíos">
            <div className={styles.taskTableWrap}>
              <table className={styles.table}>
                <thead>
                  <tr>
                    <th>Período</th>
                    <th className={styles.numCell}>Factor</th>
                    <th className={styles.numCell}>Plan. Mes</th>
                    <th className={styles.numCell}>Plan. Acum.</th>
                    <th className={styles.numCell}>Ajust. Mes</th>
                    <th className={styles.numCell}>Ajust. Acum.</th>
                    <th className={styles.numCell}>Cert. Mes</th>
                    <th className={styles.numCell}>Cert. Acum.</th>
                    <th className={styles.numCell}>Abon. Mes</th>
                    <th className={styles.numCell}>Abon. Acum.</th>
                    <th className={styles.numCell}>Desvío Real-Plan</th>
                  </tr>
                </thead>
                <tbody>
                  {curve.points.map((pt) => (
                    <tr key={pt.periodCode}>
                      <td className={styles.codeCell}>{pt.periodCode}</td>
                      <td className={styles.numCell}>{formatNumber(pt.indexFactorApplied, 4)}</td>
                      <td className={styles.numCell}>{formatMoney(pt.plannedMonthly, curve.currencyCode)}</td>
                      <td className={styles.numCell}>{formatMoney(pt.plannedCumulative, curve.currencyCode)}</td>
                      <td className={styles.numCell}>{formatMoney(pt.plannedAdjustedMonthly, curve.currencyCode)}</td>
                      <td className={styles.numCell}>{formatMoney(pt.plannedAdjustedCumulative, curve.currencyCode)}</td>
                      <td className={styles.numCell}>{formatMoney(pt.certifiedMonthly, curve.currencyCode)}</td>
                      <td className={styles.numCell}>{formatMoney(pt.certifiedCumulative, curve.currencyCode)}</td>
                      <td className={styles.numCell}>{formatMoney(pt.actualPaidMonthly, curve.currencyCode)}</td>
                      <td className={styles.numCell}>{formatMoney(pt.actualPaidCumulative, curve.currencyCode)}</td>
                      <td className={styles.numCell}>{formatMoney(pt.actualVsPlannedVariance, curve.currencyCode)}</td>
                    </tr>
                  ))}
                </tbody>
                <tfoot>
                  <tr>
                    <td>TOTAL</td>
                    <td className={styles.numCell}>—</td>
                    <td className={styles.numCell}>{formatMoney(totalPlannedMonthly, curve.currencyCode)}</td>
                    <td className={styles.numCell}>{formatMoney(curve.scheduledPlannedTotal, curve.currencyCode)}</td>
                    <td className={styles.numCell}>{formatMoney(totalAdjustedMonthly, curve.currencyCode)}</td>
                    <td className={styles.numCell}>{formatMoney(curve.plannedAdjustedTotal, curve.currencyCode)}</td>
                    <td className={styles.numCell}>{formatMoney(totalCertifiedMonthly, curve.currencyCode)}</td>
                    <td className={styles.numCell}>{formatMoney(curve.certifiedTotal, curve.currencyCode)}</td>
                    <td className={styles.numCell}>{formatMoney(totalActualMonthly, curve.currencyCode)}</td>
                    <td className={styles.numCell}>{formatMoney(curve.actualPaidTotal, curve.currencyCode)}</td>
                    <td className={styles.numCell}>
                      {formatMoney(curve.actualPaidTotal - curve.scheduledPlannedTotal, curve.currencyCode)}
                    </td>
                  </tr>
                </tfoot>
              </table>
            </div>
          </TechnicalCard>
        </>
      )}
    </div>
  );
}
