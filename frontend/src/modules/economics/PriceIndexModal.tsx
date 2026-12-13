import { useState, type FormEvent } from 'react';
import { FormField } from '../../components/ui/FormField';
import { NumericInput } from '../../components/ui/NumericInput';
import { SegmentedControl } from '../../components/ui/SegmentedControl';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import { createPriceIndex } from '../../services/economicsService';
import type { PriceIndexItem, PriceIndexType } from '../../types/economics';
import { formatPercent, formatRangeNumber } from '../../utils/formatters';
import styles from './EconomicsForm.module.css';

interface PriceIndexModalProps {
  indices: PriceIndexItem[];
  canWriteGlobal: boolean;
  defaultScope: 'global' | 'tenant';
  onClose: () => void;
  onIndexCreated: (record: PriceIndexItem) => void;
}

export function PriceIndexModal({
  indices,
  canWriteGlobal,
  defaultScope,
  onClose,
  onIndexCreated,
}: PriceIndexModalProps) {
  const [filterType, setFilterType] = useState<PriceIndexType>('ICC');
  const [scope, setScope] = useState<'global' | 'tenant'>(defaultScope);
  const [indexType, setIndexType] = useState<PriceIndexType>('ICC');
  const [periodYear, setPeriodYear] = useState('2027');
  const [periodMonth, setPeriodMonth] = useState('1');
  const [indexValue, setIndexValue] = useState('');
  const [monthlyVariation, setMonthlyVariation] = useState('');
  const [source, setSource] = useState('CAC / INDEC');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const visibleSeries = indices.filter((i) => i.indexType === filterType);

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);

    const parsedYear = Number(periodYear);
    const parsedMonth = Number(periodMonth);
    const parsedVal = Number(indexValue);
    const parsedVar = monthlyVariation.trim() === '' ? null : Number(monthlyVariation);

    if (!Number.isInteger(parsedYear) || parsedYear < 1990 || parsedYear > 2100) {
      setError('Año de período inválido.');
      return;
    }
    if (!Number.isInteger(parsedMonth) || parsedMonth < 1 || parsedMonth > 12) {
      setError('Mes de período inválido (1 a 12).');
      return;
    }
    if (!Number.isFinite(parsedVal) || parsedVal <= 0) {
      setError('El valor del índice debe ser mayor a cero.');
      return;
    }

    setBusy(true);
    try {
      const created = await createPriceIndex({
        scope: canWriteGlobal ? scope : 'tenant',
        indexType,
        periodYear: parsedYear,
        periodMonth: parsedMonth,
        indexValue: parsedVal,
        monthlyVariationPercent: parsedVar,
        source: source.trim(),
      });
      onIndexCreated(created);
      setFilterType(created.indexType);
      setIndexValue('');
      setMonthlyVariation('');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo registrar el índice.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <TechnicalModal
      title="Índices IPC / ICC"
      code="IDX-SER"
      onClose={onClose}
      footer={
        <TechnicalButton variant="secondary" onClick={onClose}>
          Cerrar
        </TechnicalButton>
      }
    >
      <div className={styles.sections}>
        {error ? (
          <div className={styles.error} role="alert">
            {error}
          </div>
        ) : null}

        <section className={styles.section}>
          <div className={styles.sectionHeader}>
            <h3 className={styles.sectionTitle}>Cargar nuevo período mensual</h3>
          </div>

          <form className={styles.form} onSubmit={(e) => void handleSubmit(e)}>
            <div className={styles.gridThree}>
              <FormField label="Índice" htmlFor="idx-type">
                <TechnicalSelect
                  id="idx-type"
                  value={indexType}
                  onChange={(e) => setIndexType(e.target.value as PriceIndexType)}
                >
                  <option value="IPC">IPC (Inflación General)</option>
                  <option value="ICC">ICC (Costo Construcción)</option>
                </TechnicalSelect>
              </FormField>
              <FormField label="Año" htmlFor="idx-year" required>
                <TechnicalInput
                  id="idx-year"
                  type="number"
                  mono
                  min={1990}
                  max={2100}
                  value={periodYear}
                  onChange={(e) => setPeriodYear(e.target.value)}
                  required
                />
              </FormField>
              <FormField label="Mes (1-12)" htmlFor="idx-month" required>
                <TechnicalInput
                  id="idx-month"
                  type="number"
                  mono
                  min={1}
                  max={12}
                  value={periodMonth}
                  onChange={(e) => setPeriodMonth(e.target.value)}
                  required
                />
              </FormField>
            </div>

            <div className={styles.gridThree}>
              <FormField label="Valor índice (6 dec.)" htmlFor="idx-val" required>
                <NumericInput
                  id="idx-val"
                  value={indexValue}
                  onChange={setIndexValue}
                  maxDecimals={6}
                  placeholder="118.250000"
                />
              </FormField>
              <FormField label="Var. mensual % (opcional)" htmlFor="idx-var">
                <NumericInput
                  id="idx-var"
                  value={monthlyVariation}
                  onChange={setMonthlyVariation}
                  maxDecimals={4}
                  allowNegative
                  placeholder="Auto si existe mes ant."
                />
              </FormField>
              <FormField label="Fuente" htmlFor="idx-source" required>
                <TechnicalInput
                  id="idx-source"
                  value={source}
                  onChange={(e) => setSource(e.target.value)}
                  required
                />
              </FormField>
            </div>

            {canWriteGlobal ? (
              <FormField label="Ámbito" htmlFor="idx-scope">
                <TechnicalSelect
                  id="idx-scope"
                  value={scope}
                  onChange={(e) => setScope(e.target.value as 'global' | 'tenant')}
                >
                  <option value="tenant">Estudio (Tenant)</option>
                  <option value="global">Global (Sistema)</option>
                </TechnicalSelect>
              </FormField>
            ) : null}

            <div className={styles.buttonRow}>
              <TechnicalButton type="submit" variant="primary" disabled={busy}>
                Guardar período
              </TechnicalButton>
            </div>
          </form>
        </section>

        <section className={styles.section}>
          <div className={styles.sectionHeader}>
            <h3 className={styles.sectionTitle}>Serie histórica ({filterType})</h3>
            <SegmentedControl
              ariaLabel="Filtrar serie histórica por tipo de índice"
              value={filterType}
              onChange={setFilterType}
              options={[
                { value: 'ICC', label: 'ICC' },
                { value: 'IPC', label: 'IPC' },
              ]}
            />
          </div>

          <div className={styles.list}>
            {visibleSeries.map((row) => (
              <div key={row.id} className={styles.rowCard}>
                <div className={styles.rowDetails}>
                  <div className={styles.mono}>
                    <strong>
                      {row.indexType} {row.periodCode}
                    </strong>{' '}
                    · Índice: {formatRangeNumber(row.indexValue)}
                  </div>
                  <div className={styles.meta}>
                    Var. mensual: {formatPercent(row.monthlyVariationPercent)} · Fuente: {row.source}
                  </div>
                </div>
                <StatusBadge label={row.scope} variant="outline" />
              </div>
            ))}
          </div>
        </section>
      </div>
    </TechnicalModal>
  );
}
