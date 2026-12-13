import { useMemo, useState } from 'react';
import { DataField } from '../../components/ui/DataField';
import { FormField } from '../../components/ui/FormField';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import { evaluateOrApplyIndexation } from '../../services/economicsService';
import type { CalculatedBudgetTree } from '../../types/budget';
import type {
  IndexationResult,
  IndexationTargetScope,
  PriceIndexItem,
  PriceIndexType,
} from '../../types/economics';
import { formatMoney, formatNumber, formatPercent } from '../../utils/formatters';
import styles from './EconomicsForm.module.css';

interface IndexationWizardModalProps {
  activeTree: CalculatedBudgetTree;
  indices: PriceIndexItem[];
  onClose: () => void;
  onApplied: (result: IndexationResult) => void;
}

export function IndexationWizardModal({
  activeTree,
  indices,
  onClose,
  onApplied,
}: IndexationWizardModalProps) {
  const [indexType, setIndexType] = useState<PriceIndexType>('ICC');
  const [targetScope, setTargetScope] = useState<IndexationTargetScope>('ALL_LOCAL');

  const series = useMemo(
    () =>
      indices
        .filter((i) => i.indexType === indexType)
        .sort((a, b) => a.periodCode.localeCompare(b.periodCode)),
    [indices, indexType],
  );

  const [basePeriodId, setBasePeriodId] = useState<string>(series[0]?.id ?? '');
  const [targetPeriodId, setTargetPeriodId] = useState<string>(
    series[series.length - 1]?.id ?? '',
  );
  const [preview, setPreview] = useState<IndexationResult | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const resolvedBaseId = series.some((s) => s.id === basePeriodId)
    ? basePeriodId
    : (series[0]?.id ?? '');
  const resolvedTargetId = series.some((s) => s.id === targetPeriodId)
    ? targetPeriodId
    : (series[series.length - 1]?.id ?? '');

  const isDraft = activeTree.status === 'BORRADOR';

  const handleRun = async (dryRun: boolean) => {
    if (!resolvedBaseId || !resolvedTargetId) {
      setError('Seleccione períodos base y destino válidos.');
      return;
    }

    setBusy(true);
    setError(null);
    try {
      const result = await evaluateOrApplyIndexation(
        activeTree.projectId,
        activeTree.budgetVersionId,
        {
          indexType,
          basePeriodId: resolvedBaseId,
          targetPeriodId: resolvedTargetId,
          targetScope,
          dryRun,
        },
      );
      if (dryRun) {
        setPreview(result);
      } else {
        onApplied(result);
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al calcular la actualización.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <TechnicalModal
      title="Reexpresar / Actualizar Presupuesto por IPC o ICC"
      code="IDX-UPD"
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          <TechnicalButton
            variant="secondary"
            disabled={busy || series.length === 0}
            onClick={() => void handleRun(true)}
          >
            Simular impacto (Dry-Run)
          </TechnicalButton>
          <TechnicalButton
            variant="primary"
            disabled={busy || !isDraft || !preview}
            onClick={() => void handleRun(false)}
          >
            Confirmar y Aplicar
          </TechnicalButton>
        </>
      }
    >
      <div className={styles.sections}>
        <div className={styles.summaryStrip}>
          <DataField label="Versión" value={`${activeTree.versionCode} (${activeTree.status})`} mono />
          <DataField
            label="Total actual local"
            value={formatMoney(activeTree.totalPrimaryCurrency, activeTree.baseCurrencyCode)}
            mono
          />
          <DataField
            label="Total actual secundario"
            value={formatMoney(activeTree.totalSecondaryCurrency, activeTree.secondaryCurrencyCode)}
            mono
          />
        </div>

        {!isDraft ? (
          <div className={styles.error} role="alert">
            La versión {activeTree.versionCode} no está en estado BORRADOR. Solo puede simular impacto; para aplicar cree una nueva versión (vN+1).
          </div>
        ) : null}

        {error ? (
          <div className={styles.error} role="alert">
            {error}
          </div>
        ) : null}

        <section className={styles.section}>
          <div className={styles.form}>
            <div className={styles.gridTwo}>
              <FormField label="Índice de ajuste" htmlFor="wiz-index">
                <TechnicalSelect
                  id="wiz-index"
                  value={indexType}
                  onChange={(e) => {
                    setIndexType(e.target.value as PriceIndexType);
                    setPreview(null);
                  }}
                >
                  <option value="ICC">ICC · Costo de la Construcción</option>
                  <option value="IPC">IPC · Índice de Precios al Consumidor</option>
                </TechnicalSelect>
              </FormField>
              <FormField label="Alcance (solo moneda local)" htmlFor="wiz-scope">
                <TechnicalSelect
                  id="wiz-scope"
                  value={targetScope}
                  onChange={(e) => {
                    setTargetScope(e.target.value as IndexationTargetScope);
                    setPreview(null);
                  }}
                >
                  <option value="ALL_LOCAL">Todos los insumos en {activeTree.baseCurrencyCode}</option>
                  <option value="MATERIALS_ONLY">Solo Materiales ({activeTree.baseCurrencyCode})</option>
                  <option value="LABOR_ONLY">Solo Mano de Obra ({activeTree.baseCurrencyCode})</option>
                </TechnicalSelect>
              </FormField>
            </div>

            <div className={styles.gridTwo}>
              <FormField label="Período Base" htmlFor="wiz-base">
                <TechnicalSelect
                  id="wiz-base"
                  value={resolvedBaseId}
                  onChange={(e) => {
                    setBasePeriodId(e.target.value);
                    setPreview(null);
                  }}
                >
                  {series.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.periodCode} · Índice {formatNumber(p.indexValue, 6)} ({p.source})
                    </option>
                  ))}
                </TechnicalSelect>
              </FormField>
              <FormField label="Período Destino" htmlFor="wiz-target">
                <TechnicalSelect
                  id="wiz-target"
                  value={resolvedTargetId}
                  onChange={(e) => {
                    setTargetPeriodId(e.target.value);
                    setPreview(null);
                  }}
                >
                  {series.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.periodCode} · Índice {formatNumber(p.indexValue, 6)} ({p.source})
                    </option>
                  ))}
                </TechnicalSelect>
              </FormField>
            </div>
          </div>
        </section>

        {preview ? (
          <section className={styles.section}>
            <div className={styles.sectionHeader}>
              <h3 className={styles.sectionTitle}>Vista previa exacta de impacto (Dry-Run)</h3>
            </div>
            <div className={styles.summaryStrip}>
              <DataField label="Coeficiente exacto" value={formatNumber(preview.factor, 6)} mono />
              <DataField
                label="Insumos alcanzados / omitidos"
                value={`${preview.affectedResourcesCount} / ${preview.skippedResourcesCount}`}
                mono
              />
              <DataField
                label={`Nuevo total (${preview.baseCurrencyCode})`}
                value={formatNumber(preview.newDirectTotalPrimary)}
                mono
              />
              <DataField
                label="Variación directa"
                value={`+${formatPercent(preview.deltaPercent)}`}
                mono
              />
            </div>

            <div className={styles.list}>
              {preview.changes.map((c) => (
                <div key={`${c.itemId}-${c.resourceId}`} className={styles.rowCard}>
                  <div className={styles.rowDetails}>
                    <div className={styles.mono}>
                      <strong>{c.itemCode}</strong> · {c.resourceCode} · {c.resourceName}
                    </div>
                    <div className={styles.meta}>
                      {formatMoney(c.oldUnitPrice, c.currencyCode)} →{' '}
                      {formatMoney(c.newUnitPrice, c.currencyCode)}
                    </div>
                  </div>
                  <StatusBadge label={c.resourceType} variant="outline" />
                </div>
              ))}
            </div>
          </section>
        ) : null}
      </div>
    </TechnicalModal>
  );
}
