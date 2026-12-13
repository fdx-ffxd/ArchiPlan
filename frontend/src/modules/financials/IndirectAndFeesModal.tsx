import { useEffect, useState, type FormEvent } from 'react';
import { DataField } from '../../components/ui/DataField';
import { FormField } from '../../components/ui/FormField';
import { NumericInput } from '../../components/ui/NumericInput';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCheckbox } from '../../components/ui/TechnicalCheckbox';
import { TechnicalCard } from '../../components/ui/TechnicalCard';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import {
  createIndirectCostItem,
  deleteIndirectCostItem,
  fetchProfessionalSummary,
  updateIndirectCostItem,
  updateProfessionalFeeConfig,
} from '../../services/financialsService';
import type {
  ContributionCalculationMode,
  FeeCalculationBase,
  FeeCalculationMode,
  IndirectCostCalculationMode,
  IndirectCostCategory,
  IndirectCostItem,
  ProfessionalBudgetSummary,
} from '../../types/financials';
import { formatMoney, formatPercent } from '../../utils/formatters';
import styles from './IndirectAndFeesModal.module.css';

interface IndirectAndFeesModalProps {
  projectId: string;
  versionId: string;
  onClose: () => void;
  onUpdated: (summary: ProfessionalBudgetSummary, code: string, message: string) => void;
}

const CATEGORY_LABELS: Record<IndirectCostCategory, string> = {
  GASTOS_GENERALES: 'Gastos Generales',
  BENEFICIO: 'Beneficio',
  IMPREVISTOS: 'Imprevistos',
  IMPUESTOS: 'Impuestos',
  FINANCIEROS: 'Financieros',
  OTROS: 'Otros',
};

const MODE_LABELS: Record<IndirectCostCalculationMode, string> = {
  PERCENTAGE_OF_DIRECT: '% sobre Costo Directo',
  PERCENTAGE_OF_SUBTOTAL: '% sobre Subtotal Acumulado',
  FIXED_AMOUNT: 'Monto Fijo',
};

export function IndirectAndFeesModal({
  projectId,
  versionId,
  onClose,
  onUpdated,
}: IndirectAndFeesModalProps) {
  const [summary, setSummary] = useState<ProfessionalBudgetSummary | null>(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const [editingItemId, setEditingItemId] = useState<string | null>(null);
  const [indCategory, setIndCategory] = useState<IndirectCostCategory>('GASTOS_GENERALES');
  const [indDescription, setIndDescription] = useState('');
  const [indMode, setIndMode] = useState<IndirectCostCalculationMode>('PERCENTAGE_OF_DIRECT');
  const [indValue, setIndValue] = useState('10.0000');
  const [indOrder, setIndOrder] = useState('1');

  const [feeMode, setFeeMode] = useState<FeeCalculationMode>('PERCENTAGE');
  const [feeBase, setFeeBase] = useState<FeeCalculationBase>('DIRECT_PLUS_INDIRECT');
  const [feeValue, setFeeValue] = useState('0.0000');
  const [pensionMode, setPensionMode] = useState<ContributionCalculationMode>('PERCENTAGE_OF_FEES');
  const [pensionValue, setPensionValue] = useState('0.0000');
  const [collegeMode, setCollegeMode] = useState<ContributionCalculationMode>('PERCENTAGE_OF_FEES');
  const [collegeValue, setCollegeValue] = useState('0.0000');
  const [clientLabel, setClientLabel] = useState(
    'Costos Indirectos, Gastos Generales y Gestión de Obra',
  );
  const [showFeesInClient, setShowFeesInClient] = useState(true);

  const hydrateFeeForm = (data: ProfessionalBudgetSummary) => {
    setFeeMode(data.feeConfig.feeMode);
    setFeeBase(data.feeConfig.feeBase);
    setFeeValue(data.feeConfig.feeValue.toFixed(4));
    setPensionMode(data.feeConfig.pensionContributionMode);
    setPensionValue(data.feeConfig.pensionContributionValue.toFixed(4));
    setCollegeMode(data.feeConfig.collegeContributionMode);
    setCollegeValue(data.feeConfig.collegeContributionValue.toFixed(4));
    setClientLabel(data.feeConfig.clientGlobalIndirectLabel);
    setShowFeesInClient(data.feeConfig.showFeesAndContributionsInClientView);
    setIndOrder(String(data.indirectCostItems.length + 1));
  };

  useEffect(() => {
    let active = true;
    setLoading(true);
    setError(null);
    void fetchProfessionalSummary(projectId, versionId)
      .then((data) => {
        if (!active) {
          return;
        }
        setSummary(data);
        hydrateFeeForm(data);
      })
      .catch((err: unknown) => {
        if (active) {
          setError(
            err instanceof ApiError
              ? err.message
              : 'No se pudo cargar la estructura de indirectos y honorarios.',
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

  const isDraft = summary?.directBudget.status === 'BORRADOR';
  const baseCur = summary?.directBudget.baseCurrencyCode ?? 'ARS';

  const resetIndirectForm = (nextOrder: number) => {
    setEditingItemId(null);
    setIndCategory('GASTOS_GENERALES');
    setIndDescription('');
    setIndMode('PERCENTAGE_OF_DIRECT');
    setIndValue('10.0000');
    setIndOrder(String(nextOrder));
  };

  const handleStartEdit = (item: IndirectCostItem) => {
    setEditingItemId(item.id);
    setIndCategory(item.category);
    setIndDescription(item.description);
    setIndMode(item.calculationMode);
    setIndValue(item.value.toFixed(4));
    setIndOrder(String(item.applicationOrder));
  };

  const handleSaveIndirect = async (e: FormEvent) => {
    e.preventDefault();
    if (!isDraft) {
      return;
    }

    const parsedValue = Number(indValue);
    const parsedOrder = Number(indOrder);
    if (!indDescription.trim()) {
      setError('La descripción del costo indirecto es obligatoria.');
      return;
    }
    if (!Number.isFinite(parsedValue) || parsedValue < 0) {
      setError('El valor debe ser un número mayor o igual a cero.');
      return;
    }

    setBusy(true);
    setError(null);
    try {
      const updated = editingItemId
        ? await updateIndirectCostItem(projectId, versionId, editingItemId, {
            category: indCategory,
            description: indDescription.trim(),
            calculationMode: indMode,
            value: parsedValue,
            applicationOrder: Number.isInteger(parsedOrder) && parsedOrder > 0 ? parsedOrder : 1,
          })
        : await createIndirectCostItem(projectId, versionId, {
            code: null,
            category: indCategory,
            description: indDescription.trim(),
            calculationMode: indMode,
            value: parsedValue,
            applicationOrder: Number.isInteger(parsedOrder) && parsedOrder > 0 ? parsedOrder : 1,
          });
      setSummary(updated);
      resetIndirectForm(updated.indirectCostItems.length + 1);
      onUpdated(updated, 'IND', 'Costos indirectos actualizados y recalculados.');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al guardar costo indirecto.');
    } finally {
      setBusy(false);
    }
  };

  const handleDeleteIndirect = async (itemId: string) => {
    if (!isDraft) {
      return;
    }

    setBusy(true);
    setError(null);
    try {
      const updated = await deleteIndirectCostItem(projectId, versionId, itemId);
      setSummary(updated);
      if (editingItemId === itemId) {
        resetIndirectForm(updated.indirectCostItems.length + 1);
      }
      onUpdated(updated, 'IND-DEL', 'Línea de costo indirecto eliminada.');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al eliminar línea indirecta.');
    } finally {
      setBusy(false);
    }
  };

  const handleSaveFees = async (e: FormEvent) => {
    e.preventDefault();
    if (!isDraft) {
      return;
    }

    const parsedFee = Number(feeValue);
    const parsedPension = Number(pensionValue);
    const parsedCollege = Number(collegeValue);
    if (
      !Number.isFinite(parsedFee) ||
      parsedFee < 0 ||
      !Number.isFinite(parsedPension) ||
      parsedPension < 0 ||
      !Number.isFinite(parsedCollege) ||
      parsedCollege < 0
    ) {
      setError('Los valores de honorarios y aportes deben ser numéricos mayores o iguales a cero.');
      return;
    }

    setBusy(true);
    setError(null);
    try {
      const updated = await updateProfessionalFeeConfig(projectId, versionId, {
        feeMode,
        feeBase,
        feeValue: parsedFee,
        pensionContributionMode: pensionMode,
        pensionContributionValue: parsedPension,
        collegeContributionMode: collegeMode,
        collegeContributionValue: parsedCollege,
        clientGlobalIndirectLabel: clientLabel.trim(),
        showFeesAndContributionsInClientView: showFeesInClient,
      });
      setSummary(updated);
      hydrateFeeForm(updated);
      onUpdated(updated, 'FEE', 'Honorarios, aportes y blindaje cliente actualizados.');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al actualizar honorarios y aportes.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <TechnicalModal
      title="Costos Indirectos, Honorarios Profesionales y Aportes"
      code="IND-HON"
      onClose={onClose}
      footer={
        <TechnicalButton variant="secondary" onClick={onClose}>
          Cerrar
        </TechnicalButton>
      }
    >
      <div className={styles.container}>
        {error ? (
          <div className={styles.errorBox} role="alert">
            {error}
          </div>
        ) : null}

        {loading || !summary ? (
          <p className={styles.meta}>Cargando configuración financiera...</p>
        ) : (
          <>
            <div className={styles.summaryStrip} aria-label="Resumen financiero consolidado">
              <DataField label="Costo Directo" value={formatMoney(summary.directTotalPrimary, baseCur)} mono />
              <DataField label="Total Indirectos" value={formatMoney(summary.indirectTotalPrimary, baseCur)} mono />
              <DataField label="Honorarios" value={formatMoney(summary.professionalFeesPrimary, baseCur)} mono />
              <DataField
                label="Aportes Prev. + Col."
                value={formatMoney(
                  summary.pensionContributionPrimary + summary.collegeContributionPrimary,
                  baseCur,
                )}
                mono
              />
              <DataField label="TOTAL GENERAL" value={formatMoney(summary.grandTotalPrimary, baseCur)} mono />
            </div>

            {!isDraft ? (
              <div className={styles.errorBox}>
                Versión {summary.directBudget.versionCode} en estado {summary.directBudget.status}: modo solo lectura.
              </div>
            ) : null}

            <div className={styles.twoSections}>
              <TechnicalCard
                code="SEC-01"
                title="1. Desglose de Costos Indirectos (Solo Vista Profesional)"
                headerRight={
                  <StatusBadge
                    label={`${summary.indirectCostItems.length} LÍNEAS`}
                    variant="outline"
                  />
                }
              >
                <div className={styles.form}>
                  {summary.indirectCostItems.length === 0 ? (
                    <p className={styles.meta}>Sin líneas de costos indirectos cargadas.</p>
                  ) : (
                    <div className={styles.list}>
                      {summary.indirectCostItems.map((item) => (
                        <div key={item.id} className={styles.itemRow}>
                          <div>
                            <div className={styles.mono}>
                              <strong>
                                {item.code} · #{item.applicationOrder}
                              </strong>{' '}
                              · {CATEGORY_LABELS[item.category]} · {item.description}
                            </div>
                            <div className={styles.meta}>
                              {MODE_LABELS[item.calculationMode]}:{' '}
                              {item.calculationMode === 'FIXED_AMOUNT'
                                ? formatMoney(item.value, baseCur)
                                : formatPercent(item.value)}{' '}
                              → <strong>{formatMoney(item.calculatedAmountPrimary, baseCur)}</strong>
                            </div>
                          </div>
                          {isDraft ? (
                            <div className={styles.actions}>
                              <TechnicalButton
                                variant="secondary"
                                size="sm"
                                disabled={busy}
                                onClick={() => handleStartEdit(item)}
                              >
                                Editar
                              </TechnicalButton>
                              <TechnicalButton
                                variant="danger"
                                size="sm"
                                disabled={busy}
                                onClick={() => void handleDeleteIndirect(item.id)}
                              >
                                Eliminar
                              </TechnicalButton>
                            </div>
                          ) : null}
                        </div>
                      ))}
                    </div>
                  )}

                  {isDraft ? (
                    <form className={styles.form} onSubmit={(e) => void handleSaveIndirect(e)}>
                      <div className={styles.gridThree}>
                        <FormField label="Categoría" htmlFor="ind-category">
                          <TechnicalSelect
                            id="ind-category"
                            value={indCategory}
                            onChange={(e) => setIndCategory(e.target.value as IndirectCostCategory)}
                          >
                            {Object.entries(CATEGORY_LABELS).map(([k, lbl]) => (
                              <option key={k} value={k}>
                                {lbl}
                              </option>
                            ))}
                          </TechnicalSelect>
                        </FormField>
                        <FormField label="Modo de cálculo" htmlFor="ind-mode">
                          <TechnicalSelect
                            id="ind-mode"
                            value={indMode}
                            onChange={(e) =>
                              setIndMode(e.target.value as IndirectCostCalculationMode)
                            }
                          >
                            {Object.entries(MODE_LABELS).map(([k, lbl]) => (
                              <option key={k} value={k}>
                                {lbl}
                              </option>
                            ))}
                          </TechnicalSelect>
                        </FormField>
                        <FormField
                          label={
                            indMode === 'FIXED_AMOUNT'
                              ? `Monto indirecto (${baseCur})`
                              : 'Valor indirecto (%)'
                          }
                          htmlFor="ind-value"
                        >
                          <NumericInput
                            id="ind-value"
                            value={indValue}
                            onChange={setIndValue}
                            maxDecimals={4}
                          />
                        </FormField>
                      </div>

                      <div className={styles.gridTwo}>
                        <FormField label="Descripción interna" htmlFor="ind-desc" required>
                          <TechnicalInput
                            id="ind-desc"
                            value={indDescription}
                            placeholder="Ej. Gastos generales de obrador y logística"
                            onChange={(e) => setIndDescription(e.target.value)}
                            required
                          />
                        </FormField>
                        <FormField label="Orden de aplicación" htmlFor="ind-order" required>
                          <TechnicalInput
                            id="ind-order"
                            type="number"
                            mono
                            min={1}
                            value={indOrder}
                            onChange={(e) => setIndOrder(e.target.value)}
                            required
                          />
                        </FormField>
                      </div>

                      <div className={styles.actions}>
                        {editingItemId ? (
                          <TechnicalButton
                            variant="secondary"
                            onClick={() => resetIndirectForm(summary.indirectCostItems.length + 1)}
                          >
                            Cancelar edición
                          </TechnicalButton>
                        ) : null}
                        <TechnicalButton type="submit" variant="primary" disabled={busy}>
                          {editingItemId ? 'Actualizar línea indirecta' : '+ Agregar línea indirecta'}
                        </TechnicalButton>
                      </div>
                    </form>
                  ) : null}
                </div>
              </TechnicalCard>

              <TechnicalCard
                code="SEC-02"
                title="2. Honorarios Profesionales, Aportes Previsionales y Colegiales"
              >
                <form className={styles.form} onSubmit={(e) => void handleSaveFees(e)}>
                  <div className={styles.gridThree}>
                    <FormField label="Modo Honorarios" htmlFor="fee-mode">
                      <TechnicalSelect
                        id="fee-mode"
                        value={feeMode}
                        disabled={!isDraft}
                        onChange={(e) => setFeeMode(e.target.value as FeeCalculationMode)}
                      >
                        <option value="PERCENTAGE">Porcentaje (%)</option>
                        <option value="FIXED_GLOBAL">Monto Fijo Global</option>
                      </TechnicalSelect>
                    </FormField>
                    <FormField label="Base de cálculo" htmlFor="fee-base">
                      <TechnicalSelect
                        id="fee-base"
                        value={feeBase}
                        disabled={!isDraft || feeMode === 'FIXED_GLOBAL'}
                        onChange={(e) => setFeeBase(e.target.value as FeeCalculationBase)}
                      >
                        <option value="DIRECT_PLUS_INDIRECT">Costo Directo + Indirectos</option>
                        <option value="DIRECT_COST">Solo Costo Directo</option>
                      </TechnicalSelect>
                    </FormField>
                    <FormField
                      label={
                        feeMode === 'FIXED_GLOBAL' ? `Honorarios (${baseCur})` : 'Honorarios (%)'
                      }
                      htmlFor="fee-val"
                    >
                      <NumericInput
                        id="fee-val"
                        value={feeValue}
                        onChange={setFeeValue}
                        maxDecimals={4}
                        disabled={!isDraft}
                      />
                    </FormField>
                  </div>

                  <div className={styles.gridTwo}>
                    <FormField label="Aportes Previsionales" htmlFor="pen-mode">
                      <TechnicalSelect
                        id="pen-mode"
                        value={pensionMode}
                        disabled={!isDraft}
                        onChange={(e) =>
                          setPensionMode(e.target.value as ContributionCalculationMode)
                        }
                      >
                        <option value="PERCENTAGE_OF_FEES">% sobre Honorarios</option>
                        <option value="PERCENTAGE_OF_WORK">% sobre Monto de Obra</option>
                        <option value="FIXED_GLOBAL">Monto Fijo Global</option>
                      </TechnicalSelect>
                    </FormField>
                    <FormField
                      label={
                        pensionMode === 'FIXED_GLOBAL'
                          ? `Aporte Previsional (${baseCur})`
                          : 'Aporte Previsional (%)'
                      }
                      htmlFor="pen-val"
                    >
                      <NumericInput
                        id="pen-val"
                        value={pensionValue}
                        onChange={setPensionValue}
                        maxDecimals={4}
                        disabled={!isDraft}
                      />
                    </FormField>
                  </div>

                  <div className={styles.gridTwo}>
                    <FormField label="Aportes Colegiales" htmlFor="col-mode">
                      <TechnicalSelect
                        id="col-mode"
                        value={collegeMode}
                        disabled={!isDraft}
                        onChange={(e) =>
                          setCollegeMode(e.target.value as ContributionCalculationMode)
                        }
                      >
                        <option value="PERCENTAGE_OF_FEES">% sobre Honorarios</option>
                        <option value="PERCENTAGE_OF_WORK">% sobre Monto de Obra</option>
                        <option value="FIXED_GLOBAL">Monto Fijo Global</option>
                      </TechnicalSelect>
                    </FormField>
                    <FormField
                      label={
                        collegeMode === 'FIXED_GLOBAL'
                          ? `Aporte Colegial (${baseCur})`
                          : 'Aporte Colegial (%)'
                      }
                      htmlFor="col-val"
                    >
                      <NumericInput
                        id="col-val"
                        value={collegeValue}
                        onChange={setCollegeValue}
                        maxDecimals={4}
                        disabled={!isDraft}
                      />
                    </FormField>
                  </div>

                  <FormField
                    label="Etiqueta Global de Costos Indirectos para Vista Cliente"
                    htmlFor="client-ind-label"
                  >
                    <TechnicalInput
                      id="client-ind-label"
                      value={clientLabel}
                      disabled={!isDraft}
                      onChange={(e) => setClientLabel(e.target.value)}
                    />
                  </FormField>

                  <div className={styles.checkboxRow}>
                    <TechnicalCheckbox
                      checked={showFeesInClient}
                      disabled={!isDraft}
                      label="Incluir Honorarios Profesionales y Aportes en Vista Cliente"
                      onChange={setShowFeesInClient}
                    />
                  </div>

                  {isDraft ? (
                    <div className={styles.actions}>
                      <TechnicalButton type="submit" variant="primary" disabled={busy}>
                        Guardar Honorarios y Aportes
                      </TechnicalButton>
                    </div>
                  ) : null}
                </form>
              </TechnicalCard>
            </div>
          </>
        )}
      </div>
    </TechnicalModal>
  );
}
