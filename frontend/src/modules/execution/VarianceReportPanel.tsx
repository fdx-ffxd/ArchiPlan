import { useCallback, useEffect, useState } from 'react';
import { DataField } from '../../components/ui/DataField';
import { KpiCard } from '../../components/ui/KpiCard';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCard } from '../../components/ui/TechnicalCard';
import { ApiError } from '../../services/apiClient';
import { fetchCalculatedBudgetTree } from '../../services/budgetService';
import { fetchVarianceReport } from '../../services/executionService';
import type { CalculatedBudgetTree, CalculatedItem, CurrencyDisplayMode } from '../../types/budget';
import type { ProjectVarianceReport, VarianceStatus } from '../../types/execution';
import { CurrencyDisplayBar } from '../economics/CurrencyDisplayBar';
import { ActualExpenseModal } from './ActualExpenseModal';
import {
  formatCurrencyDisplay,
  formatNumber,
  formatPercent,
  formatSignedPercent,
} from '../../utils/formatters';
import styles from './Execution.module.css';

interface VarianceReportPanelProps {
  projectId: string;
  versionId: string;
  currencyMode: CurrencyDisplayMode;
  onCurrencyModeChange: (mode: CurrencyDisplayMode) => void;
  onNotify: (code: string, message: string) => void;
}

const STATUS_BADGE_MAP: Record<
  VarianceStatus,
  { label: string; variant: 'solid' | 'subtle' | 'outline' | 'dashed' }
> = {
  SOBRECOSTO: { label: '[SOBRECOSTO]', variant: 'solid' },
  EN_PRESUPUESTO: { label: '[EN PRESUPUESTO]', variant: 'outline' },
  AHORRO: { label: '[AHORRO]', variant: 'subtle' },
  SIN_EJECUCION: { label: '[SIN EJECUCIÓN]', variant: 'dashed' },
};

export function VarianceReportPanel({
  projectId,
  versionId,
  currencyMode,
  onCurrencyModeChange,
  onNotify,
}: VarianceReportPanelProps) {
  const [report, setReport] = useState<ProjectVarianceReport | null>(null);
  const [tree, setTree] = useState<CalculatedBudgetTree | null>(null);
  const [expenseModalItem, setExpenseModalItem] = useState<CalculatedItem | null>(null);
  const [error, setError] = useState<string | null>(null);

  const loadData = useCallback(async () => {
    setError(null);
    try {
      const [rep, calcTree] = await Promise.all([
        fetchVarianceReport(projectId, versionId),
        fetchCalculatedBudgetTree(projectId, versionId),
      ]);
      setReport(rep);
      setTree(calcTree);
    } catch (err) {
      setError(
        err instanceof ApiError
          ? err.message
          : 'Error al cargar el análisis de desviaciones y desperdicios.',
      );
    }
  }, [projectId, versionId]);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  const findCalculatedItem = (itemId: string): CalculatedItem | null => {
    if (!tree) {
      return null;
    }
    for (const ch of tree.chapters) {
      for (const sub of ch.subChapters) {
        const found = sub.items.find((i) => i.id === itemId);
        if (found) {
          return found;
        }
      }
    }
    return null;
  };

  if (error) {
    return (
      <div className={styles.errorBox} role="alert">
        {error}
      </div>
    );
  }

  if (!report) {
    return <p className={styles.meta}>Calculando análisis de desviaciones y desperdicios...</p>;
  }

  const projectBadge = STATUS_BADGE_MAP[report.varianceStatus];

  return (
    <div className={styles.container} aria-label="Panel de Control Real y Desviaciones">
      <CurrencyDisplayBar
        baseCurrencyCode={report.baseCurrencyCode}
        secondaryCurrencyCode={report.secondaryCurrencyCode}
        appliedExchangeRateValue={report.appliedExchangeRateValue}
        appliedExchangeRateDate={report.appliedExchangeRateDate}
        appliedExchangeRateType={tree?.appliedExchangeRateType ?? 'REFERENCIA'}
        mode={currencyMode}
        onModeChange={onCurrencyModeChange}
      />

      <div className={styles.kpiGrid} aria-label="KPIs de desviaciones económicas y desperdicios">
        <KpiCard
          label="Presupuestado Directo"
          value={formatCurrencyDisplay(
            report.budgetedTotalPrimary,
            report.budgetedTotalSecondary,
            report.baseCurrencyCode,
            report.secondaryCurrencyCode,
            currencyMode,
          )}
          secondary={`Versión ${report.versionCode}`}
        />

        <KpiCard
          label="Efectivamente Abonado"
          value={formatCurrencyDisplay(
            report.actualPaidTotalPrimary,
            report.actualPaidTotalSecondary,
            report.baseCurrencyCode,
            report.secondaryCurrencyCode,
            currencyMode,
          )}
          secondary={`${report.totalExpensesCount} registro(s)`}
        />

        <KpiCard
          label="Desvío Económico Total"
          badge={<StatusBadge label={projectBadge.label} variant={projectBadge.variant} />}
          value={formatCurrencyDisplay(
            report.economicVariancePrimary,
            report.economicVarianceSecondary,
            report.baseCurrencyCode,
            report.secondaryCurrencyCode,
            currencyMode,
          )}
          secondary={`Variación ${formatSignedPercent(report.economicVariancePercent)}`}
          emphasis={report.varianceStatus === 'SOBRECOSTO'}
        />

        <KpiCard
          label="Exceso Desperdicio Valorizado"
          value={formatCurrencyDisplay(
            report.totalExcessWasteImpactPrimary,
            report.totalExcessWasteImpactSecondary,
            report.baseCurrencyCode,
            report.secondaryCurrencyCode,
            currencyMode,
          )}
          secondary={`${report.allResourceWasteVariances.length} insumo(s) relevados`}
        />
      </div>

      <div className={styles.chapterList}>
        {report.chapters.map((chapter) => {
          const chBadge = STATUS_BADGE_MAP[chapter.varianceStatus];
          return (
            <TechnicalCard
              key={chapter.chapterId}
              code={chapter.code}
              title={chapter.name}
              headerRight={
                <div className={styles.group}>
                  <StatusBadge label={chBadge.label} variant={chBadge.variant} />
                  <StatusBadge
                    label={`DESV ${formatSignedPercent(chapter.economicVariancePercent)}`}
                    variant="outline"
                  />
                </div>
              }
            >
              <div className={styles.chapterList}>
                {chapter.subChapters.map((sub) => (
                  <div key={sub.subChapterId} className={styles.subBox}>
                    <div className={styles.subHeader}>
                      <span className={styles.mono}>
                        {sub.code} · {sub.name}
                      </span>
                      <span className={styles.mono}>
                        Pres.:{' '}
                        {formatCurrencyDisplay(
                          sub.budgetedAmountPrimary,
                          sub.budgetedAmountSecondary,
                          report.baseCurrencyCode,
                          report.secondaryCurrencyCode,
                          currencyMode,
                        )}{' '}
                        · Real:{' '}
                        {formatCurrencyDisplay(
                          sub.actualPaidAmountPrimary,
                          sub.actualPaidAmountSecondary,
                          report.baseCurrencyCode,
                          report.secondaryCurrencyCode,
                          currencyMode,
                        )}
                      </span>
                    </div>

                    {sub.items.map((item) => {
                      const itemBadge = STATUS_BADGE_MAP[item.varianceStatus];
                      const calcItem = findCalculatedItem(item.itemId);
                      return (
                        <div
                          key={item.itemId}
                          className={`${styles.itemCard} ${
                            item.varianceStatus === 'SOBRECOSTO' ? styles.itemCardOverrun : ''
                          }`}
                        >
                          <div className={styles.itemTop}>
                            <span className={styles.mono}>
                              <strong>{item.code}</strong> · {item.name} ({formatNumber(item.takeoffQuantity)}{' '}
                              {item.unit})
                            </span>
                            <div className={styles.group}>
                              <StatusBadge label={itemBadge.label} variant={itemBadge.variant} />
                              {calcItem ? (
                                <TechnicalButton
                                  variant="secondary"
                                  size="sm"
                                  onClick={() => setExpenseModalItem(calcItem)}
                                >
                                  Registrar Pago ({item.expenseCount})
                                </TechnicalButton>
                              ) : null}
                            </div>
                          </div>

                          <div className={styles.metricsRow}>
                            <DataField
                              label="Presupuestado"
                              value={formatCurrencyDisplay(
                                item.budgetedAmountPrimary,
                                item.budgetedAmountSecondary,
                                report.baseCurrencyCode,
                                report.secondaryCurrencyCode,
                                currencyMode,
                              )}
                              mono
                            />
                            <DataField
                              label="Efectivamente Abonado"
                              value={formatCurrencyDisplay(
                                item.actualPaidAmountPrimary,
                                item.actualPaidAmountSecondary,
                                report.baseCurrencyCode,
                                report.secondaryCurrencyCode,
                                currencyMode,
                              )}
                              mono
                            />
                            <DataField
                              label="Desvío Económico"
                              value={`${formatCurrencyDisplay(
                                item.economicVariancePrimary,
                                item.economicVarianceSecondary,
                                report.baseCurrencyCode,
                                report.secondaryCurrencyCode,
                                currencyMode,
                              )} (${formatSignedPercent(item.economicVariancePercent)})`}
                              mono
                            />
                          </div>

                          {item.resourceWasteVariances.length > 0 ? (
                            <div className={styles.wasteBox}>
                              <span className={styles.sectionTitle}>
                                Comparativo Desperdicio Teórico vs. Desperdicio Real
                              </span>
                              {item.resourceWasteVariances.map((w) => (
                                <div key={`${item.itemId}-${w.resourceId}`} className={styles.wasteRow}>
                                  <span className={styles.mono}>
                                    <strong>{w.resourceCode}</strong> {w.resourceName} · Neto:{' '}
                                    {formatNumber(w.theoreticalNetQuantity)} {w.unit} · Teórico:{' '}
                                    {formatPercent(w.theoreticalWastePercent)} ({formatNumber(w.theoreticalWasteQuantity)}{' '}
                                    {w.unit}) vs. Real: <strong>{formatPercent(w.actualWastePercent)}</strong> (
                                    {formatNumber(w.actualWasteQuantity)} {w.unit})
                                  </span>
                                  <span className={styles.mono}>
                                    Desvío desp.: {w.excessWasteDeviation >= 0 ? '+' : ''}
                                    {formatNumber(w.excessWasteDeviation)} {w.unit} · Impacto:{' '}
                                    <strong>
                                      {formatCurrencyDisplay(
                                        w.excessWasteEconomicImpactPrimary,
                                        w.excessWasteEconomicImpactSecondary,
                                        report.baseCurrencyCode,
                                        report.secondaryCurrencyCode,
                                        currencyMode,
                                      )}
                                    </strong>
                                  </span>
                                </div>
                              ))}
                            </div>
                          ) : null}
                        </div>
                      );
                    })}
                  </div>
                ))}
              </div>
            </TechnicalCard>
          );
        })}
      </div>

      {expenseModalItem ? (
        <ActualExpenseModal
          projectId={projectId}
          versionId={versionId}
          itemId={expenseModalItem.id}
          itemCode={expenseModalItem.code}
          itemName={expenseModalItem.name}
          baseCurrencyCode={report.baseCurrencyCode}
          secondaryCurrencyCode={report.secondaryCurrencyCode}
          defaultExchangeRate={report.appliedExchangeRateValue}
          apuLines={expenseModalItem.lines}
          onClose={() => setExpenseModalItem(null)}
          onChanged={(code, message) => {
            void loadData();
            onNotify(code, message);
          }}
        />
      ) : null}
    </div>
  );
}
