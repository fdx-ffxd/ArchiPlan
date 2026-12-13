import { useState, type FormEvent } from 'react';
import { FormField } from '../../components/ui/FormField';
import { NumericInput } from '../../components/ui/NumericInput';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import {
  applySupplierQuoteToVersion,
  createSupplier,
  createSupplierQuote,
  updateSupplier,
} from '../../services/procurementService';
import type {
  ApplySupplierQuoteResult,
  ResourceQuoteComparison,
  Supplier,
  SupplierQuote,
} from '../../types/procurement';
import type { BudgetVersionSummary, ProjectSummary } from '../../types/projects';
import { formatMoney, formatRangeNumber } from '../../utils/formatters';
import styles from './Procurement.module.css';

interface SupplierFormModalProps {
  editing: Supplier | null;
  onClose: () => void;
  onSaved: (supplier: Supplier) => void;
}

export function SupplierFormModal({ editing, onClose, onSaved }: SupplierFormModalProps) {
  const [legalName, setLegalName] = useState(editing?.legalName ?? '');
  const [taxId, setTaxId] = useState(editing?.taxId ?? '');
  const [specialty, setSpecialty] = useState(editing?.specialty ?? '');
  const [contactName, setContactName] = useState(editing?.contactName ?? '');
  const [email, setEmail] = useState(editing?.email ?? '');
  const [phone, setPhone] = useState(editing?.phone ?? '');
  const [notes, setNotes] = useState(editing?.notes ?? '');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const payload = {
        legalName: legalName.trim(),
        taxId: taxId.trim() || null,
        specialty: specialty.trim(),
        contactName: contactName.trim() || null,
        email: email.trim() || null,
        phone: phone.trim() || null,
        notes: notes.trim() || null,
      };
      const saved = editing
        ? await updateSupplier(editing.id, payload)
        : await createSupplier(payload);
      onSaved(saved);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al guardar proveedor.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <TechnicalModal
      title={editing ? `Editar Proveedor · ${editing.legalName}` : 'Nuevo Proveedor'}
      code="PROV"
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          <TechnicalButton type="submit" form="supplier-form" variant="primary" disabled={busy}>
            {editing ? 'Guardar cambios' : 'Registrar proveedor'}
          </TechnicalButton>
        </>
      }
    >
      <form id="supplier-form" className={styles.form} onSubmit={(e) => void handleSubmit(e)}>
        {error ? (
          <div className={styles.errorBox} role="alert">
            {error}
          </div>
        ) : null}

        <div className={styles.gridTwo}>
          <FormField label="Razón Social" htmlFor="sup-name" required>
            <TechnicalInput
              id="sup-name"
              value={legalName}
              onChange={(e) => setLegalName(e.target.value)}
              required
            />
          </FormField>
          <FormField label="CUIT / ID Fiscal" htmlFor="sup-tax">
            <TechnicalInput
              id="sup-tax"
              mono
              value={taxId}
              onChange={(e) => setTaxId(e.target.value)}
            />
          </FormField>
        </div>

        <div className={styles.gridTwo}>
          <FormField label="Rubro / Especialidad" htmlFor="sup-spec" required>
            <TechnicalInput
              id="sup-spec"
              value={specialty}
              onChange={(e) => setSpecialty(e.target.value)}
              required
            />
          </FormField>
          <FormField label="Contacto" htmlFor="sup-contact">
            <TechnicalInput
              id="sup-contact"
              value={contactName}
              onChange={(e) => setContactName(e.target.value)}
            />
          </FormField>
        </div>

        <div className={styles.gridTwo}>
          <FormField label="Email" htmlFor="sup-email">
            <TechnicalInput
              id="sup-email"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
            />
          </FormField>
          <FormField label="Teléfono" htmlFor="sup-phone">
            <TechnicalInput
              id="sup-phone"
              value={phone}
              onChange={(e) => setPhone(e.target.value)}
            />
          </FormField>
        </div>

        <FormField label="Observaciones" htmlFor="sup-notes">
          <TechnicalInput
            id="sup-notes"
            value={notes}
            onChange={(e) => setNotes(e.target.value)}
          />
        </FormField>
      </form>
    </TechnicalModal>
  );
}

interface SupplierQuoteFormModalProps {
  supplier: Supplier;
  onClose: () => void;
  onCreated: (quote: SupplierQuote) => void;
}

export function SupplierQuoteFormModal({
  supplier,
  onClose,
  onCreated,
}: SupplierQuoteFormModalProps) {
  const [resourceCode, setResourceCode] = useState('MAT-0001');
  const [resourceName, setResourceName] = useState('');
  const [unit, setUnit] = useState('bol');
  const [currencyCode, setCurrencyCode] = useState('ARS');
  const [unitPrice, setUnitPrice] = useState('');
  const [quoteDate, setQuoteDate] = useState(new Date().toISOString().slice(0, 10));
  const [validUntilDate, setValidUntilDate] = useState('');
  const [paymentTerms, setPaymentTerms] = useState('Contado');
  const [notes, setNotes] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    const parsedPrice = Number(unitPrice);
    if (!Number.isFinite(parsedPrice) || parsedPrice <= 0) {
      setError('El precio cotizado debe ser mayor a cero.');
      return;
    }

    setBusy(true);
    setError(null);
    try {
      const created = await createSupplierQuote(supplier.id, {
        resourceCode: resourceCode.trim().toUpperCase(),
        resourceName: resourceName.trim(),
        unit: unit.trim(),
        currencyCode: currencyCode.trim().toUpperCase(),
        unitPrice: parsedPrice,
        quoteDate,
        validUntilDate: validUntilDate || null,
        paymentTerms: paymentTerms.trim() || null,
        notes: notes.trim() || null,
      });
      onCreated(created);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al registrar cotización.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <TechnicalModal
      title={`Registrar Cotización · ${supplier.legalName}`}
      code="COT"
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          <TechnicalButton type="submit" form="supplier-quote-form" variant="primary" disabled={busy}>
            Guardar cotización
          </TechnicalButton>
        </>
      }
    >
      <form id="supplier-quote-form" className={styles.form} onSubmit={(e) => void handleSubmit(e)}>
        {error ? (
          <div className={styles.errorBox} role="alert">
            {error}
          </div>
        ) : null}

        <div className={styles.gridTwo}>
          <FormField label="Código Insumo (MAT/MO/EQ/SC-0001)" htmlFor="q-code" required>
            <TechnicalInput
              id="q-code"
              mono
              value={resourceCode}
              onChange={(e) => setResourceCode(e.target.value.toUpperCase())}
              required
            />
          </FormField>
          <FormField label="Descripción del Insumo" htmlFor="q-name" required>
            <TechnicalInput
              id="q-name"
              value={resourceName}
              onChange={(e) => setResourceName(e.target.value)}
              required
            />
          </FormField>
        </div>

        <div className={styles.gridTwo}>
          <FormField label="Unidad" htmlFor="q-unit" required>
            <TechnicalInput
              id="q-unit"
              value={unit}
              onChange={(e) => setUnit(e.target.value)}
              required
            />
          </FormField>
          <FormField label="Moneda" htmlFor="q-currency">
            <TechnicalSelect
              id="q-currency"
              value={currencyCode}
              onChange={(e) => setCurrencyCode(e.target.value)}
            >
              <option value="ARS">ARS</option>
              <option value="USD">USD</option>
            </TechnicalSelect>
          </FormField>
        </div>

        <div className={styles.gridTwo}>
          <FormField label="Precio Unitario" htmlFor="q-price" required>
            <NumericInput id="q-price" value={unitPrice} onChange={setUnitPrice} maxDecimals={4} />
          </FormField>
          <FormField label="Condición de Pago" htmlFor="q-terms">
            <TechnicalInput
              id="q-terms"
              value={paymentTerms}
              onChange={(e) => setPaymentTerms(e.target.value)}
            />
          </FormField>
        </div>

        <div className={styles.gridTwo}>
          <FormField label="Fecha Cotización" htmlFor="q-date" required>
            <TechnicalInput
              id="q-date"
              type="date"
              mono
              value={quoteDate}
              onChange={(e) => setQuoteDate(e.target.value)}
              required
            />
          </FormField>
          <FormField label="Vigencia Hasta (opcional)" htmlFor="q-valid">
            <TechnicalInput
              id="q-valid"
              type="date"
              mono
              value={validUntilDate}
              onChange={(e) => setValidUntilDate(e.target.value)}
            />
          </FormField>
        </div>

        <FormField label="Observaciones" htmlFor="q-notes">
          <TechnicalInput
            id="q-notes"
            value={notes}
            onChange={(e) => setNotes(e.target.value)}
          />
        </FormField>
      </form>
    </TechnicalModal>
  );
}

interface QuoteComparisonModalProps {
  comparisons: ResourceQuoteComparison[];
  projects: ProjectSummary[];
  versions: BudgetVersionSummary[];
  selectedProjectId: string;
  selectedVersionId: string;
  onSelectProject: (projectId: string) => void;
  onSelectVersion: (versionId: string) => void;
  onClose: () => void;
  onApplied: (result: ApplySupplierQuoteResult) => void;
}

export function QuoteComparisonModal({
  comparisons,
  projects,
  versions,
  selectedProjectId,
  selectedVersionId,
  onSelectProject,
  onSelectVersion,
  onClose,
  onApplied,
}: QuoteComparisonModalProps) {
  const [busyQuoteId, setBusyQuoteId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const selectedVersion = versions.find((v) => v.id === selectedVersionId);
  const canApply = Boolean(
    selectedProjectId && selectedVersionId && selectedVersion?.status === 'BORRADOR',
  );

  const handleApply = async (quoteId: string) => {
    if (!canApply) {
      return;
    }

    setBusyQuoteId(quoteId);
    setError(null);
    try {
      const result = await applySupplierQuoteToVersion(
        selectedProjectId,
        selectedVersionId,
        quoteId,
      );
      onApplied(result);
    } catch (err) {
      setError(
        err instanceof ApiError ? err.message : 'No fue posible aplicar la cotización elegida.',
      );
    } finally {
      setBusyQuoteId(null);
    }
  };

  return (
    <TechnicalModal
      title="Comparativa · Mejor Precio por Insumo"
      code="COMP-PROV"
      onClose={onClose}
      footer={
        <TechnicalButton variant="secondary" onClick={onClose}>
          Cerrar
        </TechnicalButton>
      }
    >
      <div className={styles.form}>
        {error ? (
          <div className={styles.errorBox} role="alert">
            {error}
          </div>
        ) : null}

        <div className={styles.gridTwo}>
          <FormField label="Proyecto destino (Borrador)" htmlFor="cmp-prj">
            <TechnicalSelect
              id="cmp-prj"
              value={selectedProjectId}
              onChange={(e) => onSelectProject(e.target.value)}
            >
              {projects.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.code} · {p.name}
                </option>
              ))}
            </TechnicalSelect>
          </FormField>
          <FormField label="Versión destino" htmlFor="cmp-ver">
            <TechnicalSelect
              id="cmp-ver"
              value={selectedVersionId}
              onChange={(e) => onSelectVersion(e.target.value)}
            >
              {versions.map((v) => (
                <option key={v.id} value={v.id}>
                  {v.versionCode} ({v.status})
                </option>
              ))}
            </TechnicalSelect>
          </FormField>
        </div>

        {comparisons.length === 0 ? (
          <p className={styles.meta}>No existen cotizaciones registradas para comparar.</p>
        ) : (
          <div className={styles.comparisonList}>
            {comparisons.map((group) => (
              <div key={group.resourceCode} className={styles.comparisonGroup}>
                <div className={styles.mono}>
                  <strong>
                    {group.resourceCode} · {group.resourceName} ({group.unit})
                  </strong>{' '}
                  — Mejor: {group.bestSupplierName} (
                  {formatMoney(group.bestUnitPrice, group.bestCurrencyCode)})
                </div>
                {group.quotes.map((q) => {
                  const isBest = q.id === group.bestQuoteId;
                  return (
                    <div
                      key={q.id}
                      className={`${styles.quoteRow} ${isBest ? styles.quoteRowBest : ''}`}
                    >
                      <div>
                        <div className={styles.mono}>
                          <strong>{q.supplierName}</strong> · {q.currencyCode}{' '}
                          {formatRangeNumber(q.unitPrice, 2, 4)}
                        </div>
                        <div className={styles.meta}>
                          Fecha: {q.quoteDate}{' '}
                          {q.validUntilDate ? `· Vigencia: ${q.validUntilDate}` : ''}{' '}
                          {q.paymentTerms ? `· Pago: ${q.paymentTerms}` : ''}
                        </div>
                      </div>
                      <div className={styles.group}>
                        {isBest ? <StatusBadge label="MEJOR PRECIO" variant="solid" /> : null}
                        <TechnicalButton
                          variant="primary"
                          size="sm"
                          disabled={!canApply || busyQuoteId !== null}
                          onClick={() => void handleApply(q.id)}
                        >
                          Aplicar a borrador
                        </TechnicalButton>
                      </div>
                    </div>
                  );
                })}
              </div>
            ))}
          </div>
        )}
      </div>
    </TechnicalModal>
  );
}
