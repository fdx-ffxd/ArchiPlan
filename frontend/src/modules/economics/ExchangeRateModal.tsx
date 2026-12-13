import { useState, type FormEvent } from 'react';
import { DataField } from '../../components/ui/DataField';
import { FormField } from '../../components/ui/FormField';
import { NumericInput } from '../../components/ui/NumericInput';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import { assignVersionExchangeRate, createExchangeRate } from '../../services/economicsService';
import type { CalculatedBudgetTree } from '../../types/budget';
import type { ExchangeRateItem } from '../../types/economics';
import { formatRangeNumber } from '../../utils/formatters';
import styles from './EconomicsForm.module.css';

interface ExchangeRateModalProps {
  rates: ExchangeRateItem[];
  activeTree: CalculatedBudgetTree | null;
  canWriteGlobal: boolean;
  defaultScope: 'global' | 'tenant';
  onClose: () => void;
  onRateCreated: (rate: ExchangeRateItem) => void;
  onVersionRateAssigned: (updatedTree: CalculatedBudgetTree) => void;
}

export function ExchangeRateModal({
  rates,
  activeTree,
  canWriteGlobal,
  defaultScope,
  onClose,
  onRateCreated,
  onVersionRateAssigned,
}: ExchangeRateModalProps) {
  const [scope, setScope] = useState<'global' | 'tenant'>(defaultScope);
  const [baseCurrency, setBaseCurrency] = useState(activeTree?.baseCurrencyCode ?? 'ARS');
  const [quoteCurrency, setQuoteCurrency] = useState(activeTree?.secondaryCurrencyCode ?? 'USD');
  const [effectiveDate, setEffectiveDate] = useState(new Date().toISOString().slice(0, 10));
  const [rateValue, setRateValue] = useState('1200.000000');
  const [rateType, setRateType] = useState('MEP');
  const [sourceNote, setSourceNote] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const isDraftVersion = activeTree?.status === 'BORRADOR';

  const handleCreate = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);

    const parsedRate = Number(rateValue);
    if (!effectiveDate) {
      setError('La fecha de vigencia es obligatoria.');
      return;
    }
    if (!Number.isFinite(parsedRate) || parsedRate <= 0) {
      setError('El tipo de cambio debe ser mayor a cero.');
      return;
    }

    setBusy(true);
    try {
      const created = await createExchangeRate({
        scope: canWriteGlobal ? scope : 'tenant',
        baseCurrency: baseCurrency.trim().toUpperCase(),
        quoteCurrency: quoteCurrency.trim().toUpperCase(),
        effectiveDate,
        rate: parsedRate,
        rateType: rateType.trim().toUpperCase(),
        sourceNote: sourceNote.trim() || null,
      });
      onRateCreated(created);
      setSourceNote('');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo registrar el tipo de cambio.');
    } finally {
      setBusy(false);
    }
  };

  const handleAssign = async (rateId: string) => {
    if (!activeTree || !isDraftVersion) {
      return;
    }

    setBusy(true);
    setError(null);
    try {
      const updated = await assignVersionExchangeRate(
        activeTree.projectId,
        activeTree.budgetVersionId,
        rateId,
      );
      onVersionRateAssigned(updated);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo aplicar el tipo de cambio.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <TechnicalModal
      title="Gestión de Tipos de Cambio"
      code="FX-MGR"
      onClose={onClose}
      footer={
        <TechnicalButton variant="secondary" onClick={onClose}>
          Cerrar
        </TechnicalButton>
      }
    >
      <div className={styles.sections}>
        {activeTree ? (
          <div className={styles.summaryStrip}>
            <DataField label="Versión activa" value={`${activeTree.versionCode} (${activeTree.status})`} mono />
            <DataField
              label="TC fijado"
              value={`1 ${activeTree.secondaryCurrencyCode} = ${formatRangeNumber(activeTree.appliedExchangeRateValue)} ${activeTree.baseCurrencyCode}`}
              mono
            />
            <DataField
              label="Tipo / Fecha"
              value={`${activeTree.appliedExchangeRateType} · ${activeTree.appliedExchangeRateDate}`}
              mono
            />
          </div>
        ) : null}

        {error ? (
          <div className={styles.error} role="alert">
            {error}
          </div>
        ) : null}

        <section className={styles.section}>
          <div className={styles.sectionHeader}>
            <h3 className={styles.sectionTitle}>Registrar nuevo tipo de cambio fechado</h3>
          </div>

          <form className={styles.form} onSubmit={(e) => void handleCreate(e)}>
            <div className={styles.gridThree}>
              <FormField label="Moneda Local" htmlFor="fx-base" required>
                <TechnicalInput
                  id="fx-base"
                  mono
                  value={baseCurrency}
                  maxLength={3}
                  onChange={(e) => setBaseCurrency(e.target.value.toUpperCase())}
                  required
                />
              </FormField>
              <FormField label="Moneda Extranjera" htmlFor="fx-quote" required>
                <TechnicalInput
                  id="fx-quote"
                  mono
                  value={quoteCurrency}
                  maxLength={3}
                  onChange={(e) => setQuoteCurrency(e.target.value.toUpperCase())}
                  required
                />
              </FormField>
              <FormField label="Fecha vigencia" htmlFor="fx-date" required>
                <TechnicalInput
                  id="fx-date"
                  type="date"
                  mono
                  value={effectiveDate}
                  onChange={(e) => setEffectiveDate(e.target.value)}
                  required
                />
              </FormField>
            </div>

            <div className={styles.gridThree}>
              <FormField label="Cotización (6 dec.)" htmlFor="fx-rate" required>
                <NumericInput
                  id="fx-rate"
                  value={rateValue}
                  onChange={setRateValue}
                  maxDecimals={6}
                  placeholder="1200.000000"
                />
              </FormField>
              <FormField label="Tipo cotización" htmlFor="fx-type">
                <TechnicalSelect
                  id="fx-type"
                  value={rateType}
                  onChange={(e) => setRateType(e.target.value)}
                >
                  <option value="OFICIAL">OFICIAL</option>
                  <option value="MEP">MEP</option>
                  <option value="CONVENIO">CONVENIO</option>
                </TechnicalSelect>
              </FormField>
              {canWriteGlobal ? (
                <FormField label="Ámbito" htmlFor="fx-scope">
                  <TechnicalSelect
                    id="fx-scope"
                    value={scope}
                    onChange={(e) => setScope(e.target.value as 'global' | 'tenant')}
                  >
                    <option value="tenant">Estudio (Tenant)</option>
                    <option value="global">Global (Sistema)</option>
                  </TechnicalSelect>
                </FormField>
              ) : (
                <FormField label="Nota / Fuente" htmlFor="fx-note">
                  <TechnicalInput
                    id="fx-note"
                    value={sourceNote}
                    placeholder="Ej. BNA Vendedor cierre"
                    onChange={(e) => setSourceNote(e.target.value)}
                  />
                </FormField>
              )}
            </div>

            {canWriteGlobal ? (
              <FormField label="Nota / Fuente" htmlFor="fx-note-global">
                <TechnicalInput
                  id="fx-note-global"
                  value={sourceNote}
                  placeholder="Ej. BNA Vendedor cierre"
                  onChange={(e) => setSourceNote(e.target.value)}
                />
              </FormField>
            ) : null}

            <div className={styles.buttonRow}>
              <TechnicalButton type="submit" variant="primary" disabled={busy}>
                Guardar tipo de cambio
              </TechnicalButton>
            </div>
          </form>
        </section>

        <section className={styles.section}>
          <div className={styles.sectionHeader}>
            <h3 className={styles.sectionTitle}>Historial de cotizaciones disponibles</h3>
            <StatusBadge label={`${rates.length} REGISTROS`} variant="outline" />
          </div>

          <div className={styles.list}>
            {rates.map((item) => {
              const isActive = activeTree?.exchangeRateId === item.id;
              const matchesPair =
                activeTree &&
                item.baseCurrency === activeTree.baseCurrencyCode &&
                item.quoteCurrency === activeTree.secondaryCurrencyCode;

              return (
                <div
                  key={item.id}
                  className={`${styles.rowCard} ${isActive ? styles.rowCardActive : ''}`}
                >
                  <div className={styles.rowDetails}>
                    <div className={styles.mono}>
                      <strong>
                        1 {item.quoteCurrency} = {formatRangeNumber(item.rate)} {item.baseCurrency}
                      </strong>{' '}
                      · {item.rateType} · {item.effectiveDate}
                    </div>
                    <div className={styles.meta}>
                      {item.scope} {item.sourceNote ? `· ${item.sourceNote}` : ''}
                    </div>
                  </div>
                  <div>
                    {isActive ? (
                      <StatusBadge label="APLICADO" variant="solid" />
                    ) : matchesPair && isDraftVersion ? (
                      <TechnicalButton
                        variant="secondary"
                        size="sm"
                        disabled={busy}
                        onClick={() => void handleAssign(item.id)}
                      >
                        Aplicar a {activeTree.versionCode}
                      </TechnicalButton>
                    ) : (
                      <StatusBadge label={item.scope} variant="outline" />
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        </section>
      </div>
    </TechnicalModal>
  );
}
