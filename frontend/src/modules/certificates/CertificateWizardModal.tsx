import { useEffect, useState } from 'react';
import { DataField } from '../../components/ui/DataField';
import { FormField } from '../../components/ui/FormField';
import { NumericInput } from '../../components/ui/NumericInput';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCheckbox } from '../../components/ui/TechnicalCheckbox';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import {
  createCertificate,
  fetchCertifiableItems,
  issueCertificate,
} from '../../services/certificateService';
import { fetchExchangeRates, fetchPriceIndices } from '../../services/economicsService';
import type { CertifiableItemAvailability, WorkCertificate } from '../../types/certificates';
import type { ExchangeRateItem, PriceIndexItem } from '../../types/economics';
import type { BudgetVersionSummary } from '../../types/projects';
import { formatMoney, formatNumber, formatPercent } from '../../utils/formatters';
import styles from './Certificates.module.css';

interface CertificateWizardModalProps {
  projectId: string;
  certifiableVersions: BudgetVersionSummary[];
  onClose: () => void;
  onCompleted: (cert: WorkCertificate, issued: boolean) => void;
}

export function CertificateWizardModal({
  projectId,
  certifiableVersions,
  onClose,
  onCompleted,
}: CertificateWizardModalProps) {
  const [step, setStep] = useState<1 | 2 | 3>(1);

  const [versionId, setVersionId] = useState<string>(certifiableVersions[0]?.id ?? '');
  const [periodStart, setPeriodStart] = useState('2026-12-01');
  const [periodEnd, setPeriodEnd] = useState('2026-12-31');
  const [issueDate, setIssueDate] = useState(new Date().toISOString().slice(0, 10));
  const [rates, setRates] = useState<ExchangeRateItem[]>([]);
  const [selectedRateId, setSelectedRateId] = useState('');
  const [indices, setIndices] = useState<PriceIndexItem[]>([]);
  const [indexType, setIndexType] = useState<'' | 'IPC' | 'ICC'>('');
  const [baseIndexId, setBaseIndexId] = useState('');
  const [certIndexId, setCertIndexId] = useState('');
  const [retentionPercent, setRetentionPercent] = useState('5.0000');
  const [advancePercent, setAdvancePercent] = useState('0.0000');
  const [applyIndirects, setApplyIndirects] = useState(true);
  const [applyFees, setApplyFees] = useState(true);
  const [notes, setNotes] = useState('');

  const [availableItems, setAvailableItems] = useState<CertifiableItemAvailability[]>([]);
  const [selectedItems, setSelectedItems] = useState<Record<string, boolean>>({});
  const [quantities, setQuantities] = useState<Record<string, string>>({});

  const [createdDraft, setCreatedDraft] = useState<WorkCertificate | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!versionId && certifiableVersions.length > 0) {
      setVersionId(certifiableVersions[0].id);
    }
  }, [versionId, certifiableVersions]);

  useEffect(() => {
    void Promise.all([fetchExchangeRates(), fetchPriceIndices()])
      .then(([fx, idx]) => {
        setRates(fx);
        setIndices(idx);
      })
      .catch(() => {
        // Optional dropdown enrichment
      });
  }, []);

  const matchingIndices = indexType ? indices.filter((i) => i.indexType === indexType) : [];

  const handleGoToStep2 = async () => {
    if (!versionId) {
      setError('Debe seleccionar una versión BASE en estado EMITIDO o CONGELADO.');
      return;
    }

    setBusy(true);
    setError(null);
    try {
      const items = await fetchCertifiableItems(projectId, versionId);
      setAvailableItems(items);
      const initialSel: Record<string, boolean> = {};
      const initialQty: Record<string, string> = {};
      for (const item of items) {
        initialSel[item.projectItemId] = item.remainingQuantity > 0;
        initialQty[item.projectItemId] = '0.0000';
      }
      setSelectedItems(initialSel);
      setQuantities(initialQty);
      setStep(2);
    } catch (err) {
      setError(
        err instanceof ApiError
          ? err.message
          : 'No se pudieron obtener los ítems certificables de la versión.',
      );
    } finally {
      setBusy(false);
    }
  };

  const handleCalculateDraftStep3 = async () => {
    const lines = availableItems
      .filter((item) => selectedItems[item.projectItemId])
      .map((item) => ({
        projectItemId: item.projectItemId,
        currentPeriodQuantity: Number(quantities[item.projectItemId] ?? '0'),
      }))
      .filter((l) => Number.isFinite(l.currentPeriodQuantity) && l.currentPeriodQuantity > 0);

    if (lines.length === 0) {
      setError('Seleccione al menos un ítem con Cantidad Ejecutada mayor a cero.');
      return;
    }

    setBusy(true);
    setError(null);
    try {
      const draft = await createCertificate(projectId, {
        budgetVersionId: versionId,
        periodStart,
        periodEnd,
        issueDate,
        exchangeRateId: selectedRateId || null,
        appliedExchangeRateValue: null,
        appliedExchangeRateDate: null,
        appliedExchangeRateType: null,
        indexType: indexType || null,
        baseIndexPeriodId: indexType ? baseIndexId || null : null,
        certIndexPeriodId: indexType ? certIndexId || null : null,
        retentionFundPercent: Number(retentionPercent) || 0,
        advanceDeductionPercent: Number(advancePercent) || 0,
        applyProportionalIndirects: applyIndirects,
        applyProportionalFees: applyFees,
        notes: notes.trim() || null,
        lines,
      });
      setCreatedDraft(draft);
      setStep(3);
    } catch (err) {
      setError(
        err instanceof ApiError ? err.message : 'Error al calcular el borrador del certificado.',
      );
    } finally {
      setBusy(false);
    }
  };

  const handleIssue = async () => {
    if (!createdDraft) {
      return;
    }

    setBusy(true);
    setError(null);
    try {
      const issued = await issueCertificate(projectId, createdDraft.id);
      onCompleted(issued, true);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al emitir el certificado.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <TechnicalModal
      title="Nuevo Certificado de Obra"
      code="CERT-NEW"
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          {step === 1 ? (
            <TechnicalButton
              variant="primary"
              disabled={busy || certifiableVersions.length === 0}
              onClick={() => void handleGoToStep2()}
            >
              Paso 2: Seleccionar ítems →
            </TechnicalButton>
          ) : null}
          {step === 2 ? (
            <>
              <TechnicalButton variant="secondary" disabled={busy} onClick={() => setStep(1)}>
                ← Volver
              </TechnicalButton>
              <TechnicalButton
                variant="primary"
                disabled={busy}
                onClick={() => void handleCalculateDraftStep3()}
              >
                Paso 3: Calcular y Revisar →
              </TechnicalButton>
            </>
          ) : null}
          {step === 3 && createdDraft ? (
            <>
              <TechnicalButton
                variant="secondary"
                disabled={busy}
                onClick={() => onCompleted(createdDraft, false)}
              >
                Guardar como Borrador
              </TechnicalButton>
              <TechnicalButton
                variant="primary"
                disabled={busy}
                onClick={() => void handleIssue()}
              >
                Emitir Certificado
              </TechnicalButton>
            </>
          ) : null}
        </>
      }
    >
      <div className={styles.form}>
        <div className={styles.stepBar}>
          <div className={`${styles.stepItem} ${step === 1 ? styles.stepItemActive : ''}`}>
            1. Período y Condiciones
          </div>
          <div className={`${styles.stepItem} ${step === 2 ? styles.stepItemActive : ''}`}>
            2. Ítems y Cantidades
          </div>
          <div className={`${styles.stepItem} ${step === 3 ? styles.stepItemActive : ''}`}>
            3. Revisión y Emisión
          </div>
        </div>

        {error ? (
          <div className={styles.errorBox} role="alert">
            {error}
          </div>
        ) : null}

        {step === 1 ? (
          <div className={styles.form}>
            {certifiableVersions.length === 0 ? (
              <div className={styles.errorBox}>
                No hay versiones BASE en estado EMITIDO o CONGELADO. Emita o congele primero una
                versión de presupuesto.
              </div>
            ) : null}

            <div className={styles.gridTwo}>
              <FormField label="Versión Base Certificable" htmlFor="cert-ver">
                <TechnicalSelect
                  id="cert-ver"
                  value={versionId}
                  onChange={(e) => setVersionId(e.target.value)}
                >
                  {certifiableVersions.map((v) => (
                    <option key={v.id} value={v.id}>
                      {v.versionCode} ({v.status})
                    </option>
                  ))}
                </TechnicalSelect>
              </FormField>

              <FormField label="Tipo de Cambio Fechado" htmlFor="cert-fx">
                <TechnicalSelect
                  id="cert-fx"
                  value={selectedRateId}
                  onChange={(e) => setSelectedRateId(e.target.value)}
                >
                  <option value="">Usar TC fijado de la versión base</option>
                  {rates.map((r) => (
                    <option key={r.id} value={r.id}>
                      {r.effectiveDate} · {r.rateType} · 1 {r.quoteCurrency} ={' '}
                      {formatNumber(r.rate, 4)} {r.baseCurrency}
                    </option>
                  ))}
                </TechnicalSelect>
              </FormField>
            </div>

            <div className={styles.gridThree}>
              <FormField label="Inicio Período" htmlFor="cert-start">
                <TechnicalInput
                  id="cert-start"
                  type="date"
                  mono
                  value={periodStart}
                  onChange={(e) => setPeriodStart(e.target.value)}
                />
              </FormField>
              <FormField label="Fin Período" htmlFor="cert-end">
                <TechnicalInput
                  id="cert-end"
                  type="date"
                  mono
                  value={periodEnd}
                  onChange={(e) => setPeriodEnd(e.target.value)}
                />
              </FormField>
              <FormField label="Fecha de Emisión" htmlFor="cert-issue">
                <TechnicalInput
                  id="cert-issue"
                  type="date"
                  mono
                  value={issueDate}
                  onChange={(e) => setIssueDate(e.target.value)}
                />
              </FormField>
            </div>

            <div className={styles.gridThree}>
              <FormField label="Redeterminación IPC / ICC" htmlFor="cert-idx-type">
                <TechnicalSelect
                  id="cert-idx-type"
                  value={indexType}
                  onChange={(e) => {
                    setIndexType(e.target.value as '' | 'IPC' | 'ICC');
                    setBaseIndexId('');
                    setCertIndexId('');
                  }}
                >
                  <option value="">Sin ajuste por índice (Factor 1.000000)</option>
                  <option value="ICC">ICC (Costo de la Construcción)</option>
                  <option value="IPC">IPC (Inflación General)</option>
                </TechnicalSelect>
              </FormField>
              <FormField label="Fondo de Reparo (%)" htmlFor="cert-ret">
                <NumericInput
                  id="cert-ret"
                  value={retentionPercent}
                  onChange={setRetentionPercent}
                  maxDecimals={4}
                />
              </FormField>
              <FormField label="Deducción Anticipo (%)" htmlFor="cert-adv">
                <NumericInput
                  id="cert-adv"
                  value={advancePercent}
                  onChange={setAdvancePercent}
                  maxDecimals={4}
                />
              </FormField>
            </div>

            {indexType ? (
              <div className={styles.gridTwo}>
                <FormField label={`Período Base (${indexType})`} htmlFor="cert-idx-base">
                  <TechnicalSelect
                    id="cert-idx-base"
                    value={baseIndexId}
                    onChange={(e) => setBaseIndexId(e.target.value)}
                  >
                    <option value="">Seleccione período base...</option>
                    {matchingIndices.map((idx) => (
                      <option key={idx.id} value={idx.id}>
                        {idx.periodCode} · {formatNumber(idx.indexValue, 6)}
                      </option>
                    ))}
                  </TechnicalSelect>
                </FormField>
                <FormField label={`Período Certificado (${indexType})`} htmlFor="cert-idx-target">
                  <TechnicalSelect
                    id="cert-idx-target"
                    value={certIndexId}
                    onChange={(e) => setCertIndexId(e.target.value)}
                  >
                    <option value="">Seleccione período certificado...</option>
                    {matchingIndices.map((idx) => (
                      <option key={idx.id} value={idx.id}>
                        {idx.periodCode} · {formatNumber(idx.indexValue, 6)}
                      </option>
                    ))}
                  </TechnicalSelect>
                </FormField>
              </div>
            ) : null}

            <div className={styles.gridTwo}>
              <div className={styles.checkboxRow}>
                <TechnicalCheckbox
                  checked={applyIndirects}
                  label="Aplicar Costos Indirectos proporcionales"
                  onChange={setApplyIndirects}
                />
              </div>
              <div className={styles.checkboxRow}>
                <TechnicalCheckbox
                  checked={applyFees}
                  label="Aplicar Honorarios y Aportes proporcionales"
                  onChange={setApplyFees}
                />
              </div>
            </div>

            <FormField label="Observaciones" htmlFor="cert-notes">
              <TechnicalInput
                id="cert-notes"
                value={notes}
                onChange={(e) => setNotes(e.target.value)}
              />
            </FormField>
          </div>
        ) : null}

        {step === 2 ? (
          <div className={styles.itemList}>
            {availableItems.map((item) => {
              const checked = Boolean(selectedItems[item.projectItemId]);
              return (
                <div
                  key={item.projectItemId}
                  className={`${styles.checkCard} ${checked ? styles.checkCardSelected : ''}`}
                >
                  <div className={styles.checkTop}>
                    <div className={styles.checkboxRow}>
                      <TechnicalCheckbox
                        checked={checked}
                        disabled={item.remainingQuantity <= 0}
                        ariaLabel={`Certificar ${item.itemCode} ${item.itemName}`}
                        onChange={(nextChecked) =>
                          setSelectedItems((prev) => ({
                            ...prev,
                            [item.projectItemId]: nextChecked,
                          }))
                        }
                      />
                      <span className={styles.mono}>
                        <strong>{item.itemCode}</strong> · {item.itemName} ({item.unit})
                      </span>
                    </div>
                    <StatusBadge label={item.sourceVersionCode} variant="outline" />
                  </div>

                  <div className={styles.metricsRow}>
                    <DataField
                      label="Contratada"
                      value={`${formatNumber(item.contractQuantity, 4)} ${item.unit}`}
                      mono
                    />
                    <DataField
                      label="Ejecutada Anterior"
                      value={`${formatNumber(item.previousCertifiedQuantity, 4)} ${item.unit}`}
                      mono
                    />
                    <DataField
                      label="Saldo Restante"
                      value={`${formatNumber(item.remainingQuantity, 4)} ${item.unit}`}
                      mono
                    />
                    <FormField
                      label={`Cantidad Período (${item.itemCode})`}
                      htmlFor={`qty-${item.projectItemId}`}
                    >
                      <NumericInput
                        id={`qty-${item.projectItemId}`}
                        value={quantities[item.projectItemId] ?? '0.0000'}
                        disabled={!checked || item.remainingQuantity <= 0}
                        onChange={(val) =>
                          setQuantities((prev) => ({ ...prev, [item.projectItemId]: val }))
                        }
                        maxDecimals={4}
                      />
                    </FormField>
                  </div>
                </div>
              );
            })}
          </div>
        ) : null}

        {step === 3 && createdDraft ? (
          <div className={styles.form} aria-label="Revisión de totales del certificado">
            <div className={styles.metricsRow}>
              <DataField label="Certificado" value={createdDraft.certificateNumber} mono />
              <DataField
                label="Avance Acumulado"
                value={`${formatPercent(createdDraft.overallAccumulatedPercent)} (+${formatPercent(createdDraft.overallCurrentPercent)})`}
                mono
              />
              <DataField
                label="Directo del Período"
                value={formatMoney(
                  createdDraft.directCurrentPeriodAmount,
                  createdDraft.baseCurrencyCode,
                )}
                mono
              />
              <DataField
                label="Indirectos + Honorarios"
                value={formatMoney(
                  createdDraft.proportionalIndirectsAmount + createdDraft.proportionalFeesAmount,
                  createdDraft.baseCurrencyCode,
                )}
                mono
              />
              <DataField
                label={`Ajuste Índice (${formatNumber(createdDraft.indexAdjustmentFactor, 6)})`}
                value={formatMoney(createdDraft.indexAdjustmentAmount, createdDraft.baseCurrencyCode)}
                mono
              />
              <DataField
                label="Fondo Reparo + Anticipo"
                value={formatMoney(
                  createdDraft.retentionFundAmount + createdDraft.advanceDeductionAmount,
                  createdDraft.baseCurrencyCode,
                )}
                mono
              />
              <DataField
                label="NETO A PAGAR (LOCAL)"
                value={formatMoney(createdDraft.netPayablePrimary, createdDraft.baseCurrencyCode)}
                mono
              />
              <DataField
                label="NETO A PAGAR (SECUNDARIA)"
                value={formatMoney(
                  createdDraft.netPayableSecondary,
                  createdDraft.secondaryCurrencyCode,
                )}
                mono
              />
            </div>
          </div>
        ) : null}
      </div>
    </TechnicalModal>
  );
}
