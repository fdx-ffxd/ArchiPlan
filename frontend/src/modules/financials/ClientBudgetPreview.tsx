import { useEffect, useState } from 'react';
import { DataField } from '../../components/ui/DataField';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalCard } from '../../components/ui/TechnicalCard';
import { ApiError } from '../../services/apiClient';
import { fetchClientBudgetView } from '../../services/financialsService';
import type { CurrencyDisplayMode } from '../../types/budget';
import type { ClientBudgetSummary } from '../../types/financials';
import { CurrencyDisplayBar } from '../economics/CurrencyDisplayBar';
import { formatCurrencyDisplay, formatNumber, formatPercent } from '../../utils/formatters';
import styles from './ClientBudgetPreview.module.css';

interface ClientBudgetPreviewProps {
  projectId: string;
  versionId: string;
  currencyMode: CurrencyDisplayMode;
  onCurrencyModeChange: (mode: CurrencyDisplayMode) => void;
}

export function ClientBudgetPreview({
  projectId,
  versionId,
  currencyMode,
  onCurrencyModeChange,
}: ClientBudgetPreviewProps) {
  const [data, setData] = useState<ClientBudgetSummary | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    setLoading(true);
    setError(null);
    void fetchClientBudgetView(projectId, versionId)
      .then((res) => {
        if (active) {
          setData(res);
        }
      })
      .catch((err: unknown) => {
        if (active) {
          setError(
            err instanceof ApiError
              ? err.message
              : 'No se pudo cargar la Vista Cliente del presupuesto.',
          );
        }
      })
      .finally(() => {
        if (active) {
          setLoading(false);
        }
      });

    return () => {
      active = false;
    };
  }, [projectId, versionId]);

  if (loading) {
    return <p>Cargando Vista Cliente blindada...</p>;
  }

  if (error || !data) {
    return (
      <div className={styles.errorBox} role="alert">
        {error ?? 'No hay datos disponibles para Vista Cliente.'}
      </div>
    );
  }

  return (
    <div className={styles.container} aria-label="Vista Cliente blindada">
      <div className={styles.shieldBanner}>
        <span>VISTA CLIENTE · PRESENTACIÓN COMERCIAL BLINDADA</span>
        <StatusBadge label={`${data.versionCode} · ${data.status}`} variant="solid" />
      </div>

      <CurrencyDisplayBar
        baseCurrencyCode={data.baseCurrencyCode}
        secondaryCurrencyCode={data.secondaryCurrencyCode}
        appliedExchangeRateValue={data.appliedExchangeRateValue}
        appliedExchangeRateDate={data.appliedExchangeRateDate}
        appliedExchangeRateType={data.appliedExchangeRateType}
        mode={currencyMode}
        onModeChange={onCurrencyModeChange}
      />

      <div className={styles.chapterList}>
        {data.chapters.map((chapter) => (
          <TechnicalCard
            key={chapter.id}
            code={chapter.code}
            title={chapter.name}
            headerRight={
              <StatusBadge
                label={formatCurrencyDisplay(
                  chapter.subtotalPrimary,
                  chapter.subtotalSecondary,
                  data.baseCurrencyCode,
                  data.secondaryCurrencyCode,
                  currencyMode,
                )}
                variant="solid"
              />
            }
          >
            <div className={styles.subList}>
              {chapter.subChapters.map((sub) => (
                <div key={sub.id} className={styles.subBox}>
                  <div className={styles.subTitle}>
                    <span className={styles.mono}>
                      {sub.code} · {sub.name}
                    </span>
                    <span className={styles.mono}>
                      {formatCurrencyDisplay(
                        sub.subtotalPrimary,
                        sub.subtotalSecondary,
                        data.baseCurrencyCode,
                        data.secondaryCurrencyCode,
                        currencyMode,
                      )}
                    </span>
                  </div>

                  {sub.items.map((item) => (
                    <div key={item.id} className={styles.itemRow}>
                      <span className={styles.mono}>
                        <strong>{item.code}</strong>
                      </span>
                      <span>{item.name}</span>
                      <span className={`${styles.mono} ${styles.right}`}>
                        {formatNumber(item.takeoffQuantity)} {item.unit}
                      </span>
                      <span className={`${styles.mono} ${styles.right}`}>
                        PU:{' '}
                        {formatCurrencyDisplay(
                          item.unitPricePrimary,
                          item.unitPriceSecondary,
                          data.baseCurrencyCode,
                          data.secondaryCurrencyCode,
                          currencyMode,
                        )}
                      </span>
                      <span className={`${styles.mono} ${styles.right}`}>
                        <strong>
                          {formatCurrencyDisplay(
                            item.subtotalPrimary,
                            item.subtotalSecondary,
                            data.baseCurrencyCode,
                            data.secondaryCurrencyCode,
                            currencyMode,
                          )}
                        </strong>
                      </span>
                    </div>
                  ))}
                </div>
              ))}
            </div>
          </TechnicalCard>
        ))}

        {/* ÚNICO ÍTEM GLOBAL DE COSTOS INDIRECTOS */}
        <TechnicalCard
          code={data.globalIndirectCostItem.code}
          title={data.globalIndirectCostItem.label}
          headerRight={
            <StatusBadge
              label={formatCurrencyDisplay(
                data.globalIndirectCostItem.amountPrimary,
                data.globalIndirectCostItem.amountSecondary,
                data.baseCurrencyCode,
                data.secondaryCurrencyCode,
                currencyMode,
              )}
              variant="solid"
            />
          }
        >
          <DataField
            label="Ítem Global Consolidado"
            value={`${data.globalIndirectCostItem.label} · Incidencia ${formatPercent(data.globalIndirectCostItem.incidencePercent)}`}
            mono
          />
        </TechnicalCard>
      </div>

      <div className={styles.summaryGrid}>
        <TechnicalCard code="SUB-OBR" title="Subtotal Obra (Ítems + Gestión Global)">
          <DataField
            label="Subtotal de Obra"
            value={formatCurrencyDisplay(
              data.workSubtotalPrimary,
              data.workSubtotalSecondary,
              data.baseCurrencyCode,
              data.secondaryCurrencyCode,
              currencyMode,
            )}
            mono
          />
        </TechnicalCard>

        {data.feesAndContributions ? (
          <TechnicalCard code="HON-APO" title="Honorarios Profesionales y Aportes">
            <DataField
              label="Honorarios Profesionales"
              value={formatCurrencyDisplay(
                data.feesAndContributions.professionalFeesPrimary,
                data.feesAndContributions.professionalFeesSecondary,
                data.baseCurrencyCode,
                data.secondaryCurrencyCode,
                currencyMode,
              )}
              mono
            />
            <DataField
              label="Aportes Previsionales"
              value={formatCurrencyDisplay(
                data.feesAndContributions.pensionContributionPrimary,
                data.feesAndContributions.pensionContributionSecondary,
                data.baseCurrencyCode,
                data.secondaryCurrencyCode,
                currencyMode,
              )}
              mono
            />
            <DataField
              label="Aportes Colegiales"
              value={formatCurrencyDisplay(
                data.feesAndContributions.collegeContributionPrimary,
                data.feesAndContributions.collegeContributionSecondary,
                data.baseCurrencyCode,
                data.secondaryCurrencyCode,
                currencyMode,
              )}
              mono
            />
          </TechnicalCard>
        ) : null}

        <TechnicalCard
          code="TOT-CLI"
          title="TOTAL PRESUPUESTO CLIENTE"
          headerRight={<StatusBadge label="PRESUPUESTO FINAL" variant="solid" />}
        >
          <DataField
            label="Importe Total"
            value={formatCurrencyDisplay(
              data.clientGrandTotalPrimary,
              data.clientGrandTotalSecondary,
              data.baseCurrencyCode,
              data.secondaryCurrencyCode,
              currencyMode,
            )}
            mono
          />
        </TechnicalCard>
      </div>
    </div>
  );
}
