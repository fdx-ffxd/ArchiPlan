import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { FormField } from '../../components/ui/FormField';
import { NumericInput } from '../../components/ui/NumericInput';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import {
  createActualExpense,
  deleteActualExpense,
  fetchActualExpenses,
} from '../../services/executionService';
import type { CalculatedApuLine } from '../../types/budget';
import type { ActualExecutionExpense, ExecutionExpenseCategory } from '../../types/execution';
import { formatMoney, formatNumber } from '../../utils/formatters';
import styles from './Execution.module.css';

interface ActualExpenseModalProps {
  projectId: string;
  versionId: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  baseCurrencyCode: string;
  secondaryCurrencyCode: string;
  defaultExchangeRate: number;
  apuLines: CalculatedApuLine[];
  onClose: () => void;
  onChanged: (code: string, message: string) => void;
}

const CATEGORY_LABELS: Record<ExecutionExpenseCategory, string> = {
  MATERIAL: 'Material',
  MANO_DE_OBRA: 'Mano de Obra',
  EQUIPO: 'Equipo',
  SUBCONTRATO: 'Subcontrato',
  ITEM_GLOBAL: 'Ítem Global',
};

export function ActualExpenseModal({
  projectId,
  versionId,
  itemId,
  itemCode,
  itemName,
  baseCurrencyCode,
  secondaryCurrencyCode,
  defaultExchangeRate,
  apuLines,
  onClose,
  onChanged,
}: ActualExpenseModalProps) {
  const [expenses, setExpenses] = useState<ActualExecutionExpense[]>([]);
  const [resourceId, setResourceId] = useState('');
  const [category, setCategory] = useState<ExecutionExpenseCategory>('MATERIAL');
  const [paymentDate, setPaymentDate] = useState(new Date().toISOString().slice(0, 10));
  const [supplierName, setSupplierName] = useState('');
  const [invoiceNumber, setInvoiceNumber] = useState('');
  const [actualQuantity, setActualQuantity] = useState('');
  const [paidAmount, setPaidAmount] = useState('');
  const [currencyCode, setCurrencyCode] = useState(baseCurrencyCode);
  const [appliedRate, setAppliedRate] = useState(defaultExchangeRate.toFixed(6));
  const [notes, setNotes] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const loadExpenses = useCallback(async () => {
    try {
      const list = await fetchActualExpenses(projectId, { versionId, itemId });
      setExpenses(list);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudieron cargar los pagos reales.');
    }
  }, [projectId, versionId, itemId]);

  useEffect(() => {
    void loadExpenses();
  }, [loadExpenses]);

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    const parsedQty = actualQuantity.trim() === '' ? 0 : Number(actualQuantity);
    const parsedPaid = Number(paidAmount);
    const parsedRate = Number(appliedRate);

    if (!Number.isFinite(parsedQty) || parsedQty < 0) {
      setError('La cantidad real no puede ser negativa.');
      return;
    }
    if (!Number.isFinite(parsedPaid) || parsedPaid <= 0) {
      setError('El monto efectivamente abonado debe ser mayor a cero.');
      return;
    }
    if (!Number.isFinite(parsedRate) || parsedRate <= 0) {
      setError('El tipo de cambio aplicado debe ser mayor a cero.');
      return;
    }

    setBusy(true);
    setError(null);
    try {
      await createActualExpense(projectId, {
        budgetVersionId: versionId,
        projectItemId: itemId,
        projectItemResourceId: resourceId || null,
        paymentDate,
        supplierId: null,
        supplierName: supplierName.trim() || null,
        invoiceNumber: invoiceNumber.trim() || null,
        actualQuantity: parsedQty,
        paidAmount: parsedPaid,
        currencyCode,
        appliedExchangeRate: parsedRate,
        category,
        notes: notes.trim() || null,
      });
      setActualQuantity('');
      setPaidAmount('');
      setInvoiceNumber('');
      setNotes('');
      await loadExpenses();
      onChanged('REAL', `Pago / consumo real registrado en ítem ${itemCode}.`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al registrar pago real.');
    } finally {
      setBusy(false);
    }
  };

  const handleDelete = async (expenseId: string) => {
    setBusy(true);
    setError(null);
    try {
      await deleteActualExpense(projectId, expenseId);
      await loadExpenses();
      onChanged('REAL-DEL', `Pago real eliminado del ítem ${itemCode}.`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al eliminar pago real.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <TechnicalModal
      title={`Registrar Pago / Consumo Real · ${itemCode} ${itemName}`}
      code="EJEC-REAL"
      onClose={onClose}
      footer={
        <TechnicalButton variant="secondary" onClick={onClose}>
          Cerrar
        </TechnicalButton>
      }
    >
      <div className={styles.sections}>
        {error ? (
          <div className={styles.errorBox} role="alert">
            {error}
          </div>
        ) : null}

        <form className={styles.form} onSubmit={(e) => void handleSubmit(e)}>
          <div className={styles.gridTwo}>
            <FormField
              label="Insumo del APU (opcional para desperdicio real)"
              htmlFor="exp-res"
            >
              <TechnicalSelect
                id="exp-res"
                value={resourceId}
                onChange={(e) => setResourceId(e.target.value)}
              >
                <option value="">Ítem global (sin vincular a insumo puntual)</option>
                {apuLines.map((line) => (
                  <option key={line.id} value={line.id}>
                    {line.resourceCode} · {line.resourceName} ({line.unit})
                  </option>
                ))}
              </TechnicalSelect>
            </FormField>

            <FormField label="Categoría" htmlFor="exp-cat">
              <TechnicalSelect
                id="exp-cat"
                value={category}
                onChange={(e) => setCategory(e.target.value as ExecutionExpenseCategory)}
              >
                {Object.entries(CATEGORY_LABELS).map(([k, lbl]) => (
                  <option key={k} value={k}>
                    {lbl}
                  </option>
                ))}
              </TechnicalSelect>
            </FormField>
          </div>

          <div className={styles.gridThree}>
            <FormField label="Fecha de pago" htmlFor="exp-date" required>
              <TechnicalInput
                id="exp-date"
                type="date"
                mono
                value={paymentDate}
                onChange={(e) => setPaymentDate(e.target.value)}
                required
              />
            </FormField>
            <FormField label="Proveedor (opcional)" htmlFor="exp-sup">
              <TechnicalInput
                id="exp-sup"
                value={supplierName}
                placeholder="Ej. Corralón Norte"
                onChange={(e) => setSupplierName(e.target.value)}
              />
            </FormField>
            <FormField label="Comprobante / Factura" htmlFor="exp-inv">
              <TechnicalInput
                id="exp-inv"
                mono
                value={invoiceNumber}
                placeholder="FC-A-0001-00001234"
                onChange={(e) => setInvoiceNumber(e.target.value)}
              />
            </FormField>
          </div>

          <div className={styles.gridThree}>
            <FormField label="Cantidad real consumida" htmlFor="exp-qty">
              <NumericInput
                id="exp-qty"
                value={actualQuantity}
                onChange={setActualQuantity}
                maxDecimals={4}
                placeholder="0.0000"
              />
            </FormField>
            <FormField label="Monto efectivamente abonado" htmlFor="exp-paid" required>
              <NumericInput
                id="exp-paid"
                value={paidAmount}
                onChange={setPaidAmount}
                maxDecimals={4}
                placeholder="0.0000"
              />
            </FormField>
            <FormField label="Moneda de pago" htmlFor="exp-cur">
              <TechnicalSelect
                id="exp-cur"
                value={currencyCode}
                onChange={(e) => setCurrencyCode(e.target.value)}
              >
                <option value={baseCurrencyCode}>{baseCurrencyCode}</option>
                <option value={secondaryCurrencyCode}>{secondaryCurrencyCode}</option>
              </TechnicalSelect>
            </FormField>
          </div>

          <div className={styles.gridTwo}>
            <FormField label="TC aplicado a la fecha de pago" htmlFor="exp-rate">
              <NumericInput
                id="exp-rate"
                value={appliedRate}
                onChange={setAppliedRate}
                maxDecimals={6}
              />
            </FormField>
            <FormField label="Observaciones" htmlFor="exp-notes">
              <TechnicalInput
                id="exp-notes"
                value={notes}
                onChange={(e) => setNotes(e.target.value)}
              />
            </FormField>
          </div>

          <div className={styles.actionsRight}>
            <TechnicalButton type="submit" variant="primary" disabled={busy}>
              + Registrar Pago / Consumo Real
            </TechnicalButton>
          </div>
        </form>

        <section className={styles.section}>
          <div className={styles.sectionHeader}>
            <span className={styles.sectionTitle}>Pagos registrados en este ítem</span>
            <StatusBadge label={`${expenses.length} REGISTROS`} variant="outline" />
          </div>
          {expenses.length === 0 ? (
            <p className={styles.meta}>Sin pagos reales registrados para este ítem.</p>
          ) : (
            <div className={styles.list}>
              {expenses.map((exp) => (
                <div key={exp.id} className={styles.expenseRow}>
                  <div>
                    <div className={styles.mono}>
                      <strong>{exp.paymentDate}</strong> ·{' '}
                      {formatMoney(exp.paidAmount, exp.currencyCode)} · Cant.:{' '}
                      {formatNumber(exp.actualQuantity, 4)} · TC{' '}
                      {formatNumber(exp.appliedExchangeRate, 4)}
                    </div>
                    <div className={styles.meta}>
                      {CATEGORY_LABELS[exp.category]}
                      {exp.invoiceNumber ? ` · Comp.: ${exp.invoiceNumber}` : ''}
                      {exp.supplierName ? ` · ${exp.supplierName}` : ''}
                    </div>
                  </div>
                  <div className={styles.group}>
                    <StatusBadge label={exp.category} variant="outline" />
                    <TechnicalButton
                      variant="danger"
                      size="sm"
                      disabled={busy}
                      onClick={() => void handleDelete(exp.id)}
                    >
                      Eliminar
                    </TechnicalButton>
                  </div>
                </div>
              ))}
            </div>
          )}
        </section>
      </div>
    </TechnicalModal>
  );
}
