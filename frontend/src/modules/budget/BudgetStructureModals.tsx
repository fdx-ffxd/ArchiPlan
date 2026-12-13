import { useState, type FormEvent } from 'react';
import { FormField } from '../../components/ui/FormField';
import { NumericInput } from '../../components/ui/NumericInput';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { TechnicalTextarea } from '../../components/ui/TechnicalTextarea';
import { ApiError } from '../../services/apiClient';
import {
  createBudgetChapter,
  createBudgetItem,
  createBudgetSubChapter,
  updateBudgetChapter,
  updateBudgetItem,
  updateBudgetSubChapter,
} from '../../services/budgetService';
import type {
  CalculatedBudgetTree,
  CalculatedChapter,
  CalculatedItem,
  CalculatedSubChapter,
} from '../../types/budget';
import { CANONICAL_UNITS, LABOR_TRADES } from '../../types/catalog';
import styles from './BudgetForm.module.css';

export function BudgetChapterModal({
  projectId,
  versionId,
  editingChapter,
  nextSortOrder,
  onClose,
  onSaved,
}: {
  projectId: string;
  versionId: string;
  editingChapter: CalculatedChapter | null;
  nextSortOrder: number;
  onClose: () => void;
  onSaved: (tree: CalculatedBudgetTree, message: string) => void;
}) {
  const [code, setCode] = useState(editingChapter?.code ?? '');
  const [name, setName] = useState(editingChapter?.name ?? '');
  const [description, setDescription] = useState(editingChapter?.description ?? '');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);
    if (!name.trim()) {
      setErrorMessage('El nombre del rubro es obligatorio.');
      return;
    }

    setSaving(true);
    try {
      const updatedTree = editingChapter
        ? await updateBudgetChapter(projectId, versionId, editingChapter.id, {
            name: name.trim(),
            description: description.trim() || null,
            sortOrder: editingChapter.sortOrder,
          })
        : await createBudgetChapter(projectId, versionId, {
            code: code.trim() ? code.trim().toUpperCase() : null,
            name: name.trim(),
            description: description.trim() || null,
            sortOrder: nextSortOrder,
          });
      onSaved(
        updatedTree,
        editingChapter ? `Rubro ${editingChapter.code} actualizado.` : 'Rubro agregado al presupuesto.',
      );
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al guardar rubro.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <TechnicalModal
      title={editingChapter ? `Editar Rubro ${editingChapter.code}` : 'Nuevo Rubro de Presupuesto'}
      code={editingChapter ? editingChapter.code : 'RXX'}
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          <TechnicalButton type="submit" form="budget-ch-form" variant="primary" disabled={saving}>
            {saving ? 'Guardando...' : 'Guardar rubro'}
          </TechnicalButton>
        </>
      }
    >
      <form id="budget-ch-form" className={styles.form} onSubmit={(e) => void handleSubmit(e)}>
        {!editingChapter ? (
          <FormField label="Código (opcional, autogenerado si vacío)" htmlFor="bch-code">
            <TechnicalInput
              id="bch-code"
              mono
              value={code}
              onChange={(e) => setCode(e.target.value)}
              placeholder="Ej. R01"
            />
          </FormField>
        ) : null}

        <FormField label="Nombre del rubro" htmlFor="bch-name" required>
          <TechnicalInput
            id="bch-name"
            value={name}
            onChange={(e) => setName(e.target.value)}
          />
        </FormField>

        <FormField label="Descripción (opcional)" htmlFor="bch-desc">
          <TechnicalTextarea
            id="bch-desc"
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
        </FormField>

        {errorMessage ? (
          <div className={styles.errorBox} role="alert">
            {errorMessage}
          </div>
        ) : null}
      </form>
    </TechnicalModal>
  );
}

export function BudgetSubChapterModal({
  projectId,
  versionId,
  parentChapter,
  editingSubChapter,
  onClose,
  onSaved,
}: {
  projectId: string;
  versionId: string;
  parentChapter: CalculatedChapter;
  editingSubChapter: CalculatedSubChapter | null;
  onClose: () => void;
  onSaved: (tree: CalculatedBudgetTree, message: string) => void;
}) {
  const [code, setCode] = useState(editingSubChapter?.code ?? '');
  const [name, setName] = useState(editingSubChapter?.name ?? '');
  const [description, setDescription] = useState(editingSubChapter?.description ?? '');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);
    if (!name.trim()) {
      setErrorMessage('El nombre del subrubro es obligatorio.');
      return;
    }

    setSaving(true);
    try {
      const updatedTree = editingSubChapter
        ? await updateBudgetSubChapter(projectId, versionId, editingSubChapter.id, {
            name: name.trim(),
            description: description.trim() || null,
            sortOrder: editingSubChapter.sortOrder,
          })
        : await createBudgetSubChapter(projectId, versionId, parentChapter.id, {
            code: code.trim() ? code.trim().toUpperCase() : null,
            name: name.trim(),
            description: description.trim() || null,
            sortOrder: parentChapter.subChapters.length + 1,
          });
      onSaved(
        updatedTree,
        editingSubChapter ? `Subrubro ${editingSubChapter.code} actualizado.` : 'Subrubro agregado.',
      );
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al guardar subrubro.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <TechnicalModal
      title={
        editingSubChapter
          ? `Editar Subrubro ${editingSubChapter.code}`
          : `Nuevo Subrubro en ${parentChapter.code}`
      }
      code={editingSubChapter ? editingSubChapter.code : `${parentChapter.code}.XX`}
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          <TechnicalButton type="submit" form="budget-sub-form" variant="primary" disabled={saving}>
            {saving ? 'Guardando...' : 'Guardar subrubro'}
          </TechnicalButton>
        </>
      }
    >
      <form id="budget-sub-form" className={styles.form} onSubmit={(e) => void handleSubmit(e)}>
        {!editingSubChapter ? (
          <FormField label="Código (opcional, autogenerado si vacío)" htmlFor="bsub-code">
            <TechnicalInput
              id="bsub-code"
              mono
              value={code}
              onChange={(e) => setCode(e.target.value)}
              placeholder={`${parentChapter.code}.01`}
            />
          </FormField>
        ) : null}

        <FormField label="Nombre del subrubro" htmlFor="bsub-name" required>
          <TechnicalInput
            id="bsub-name"
            value={name}
            onChange={(e) => setName(e.target.value)}
          />
        </FormField>

        <FormField label="Descripción (opcional)" htmlFor="bsub-desc">
          <TechnicalTextarea
            id="bsub-desc"
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
        </FormField>

        {errorMessage ? (
          <div className={styles.errorBox} role="alert">
            {errorMessage}
          </div>
        ) : null}
      </form>
    </TechnicalModal>
  );
}

export function BudgetItemModal({
  projectId,
  versionId,
  parentSubChapter,
  editingItem,
  onClose,
  onSaved,
}: {
  projectId: string;
  versionId: string;
  parentSubChapter: CalculatedSubChapter;
  editingItem: CalculatedItem | null;
  onClose: () => void;
  onSaved: (tree: CalculatedBudgetTree, message: string) => void;
}) {
  const [code, setCode] = useState(editingItem?.code ?? '');
  const [name, setName] = useState(editingItem?.name ?? '');
  const [unit, setUnit] = useState(editingItem?.unit ?? 'm2');
  const [quantity, setQuantity] = useState(
    editingItem ? editingItem.takeoffQuantity.toFixed(4) : '1.0000',
  );
  const [technicalDescription, setTechnicalDescription] = useState(
    editingItem?.technicalDescription ?? '',
  );
  const [laborTrade, setLaborTrade] = useState(editingItem?.laborTrade ?? 'ALBANILERIA');
  const [crewComposition, setCrewComposition] = useState(editingItem?.crewComposition ?? '');
  const [standardLaborHours, setStandardLaborHours] = useState(
    editingItem?.standardLaborHoursPerUnit !== undefined
      ? editingItem.standardLaborHoursPerUnit.toFixed(4)
      : '0.0000',
  );
  const [conditioningFactor, setConditioningFactor] = useState(
    editingItem?.laborConditioningFactor !== undefined
      ? editingItem.laborConditioningFactor.toFixed(4)
      : '1.0000',
  );
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);
    if (!name.trim() || !unit.trim()) {
      setErrorMessage('Nombre y unidad de medida son obligatorios.');
      return;
    }

    const parsedQuantity = Number(quantity || '0');
    if (!Number.isFinite(parsedQuantity) || parsedQuantity < 0) {
      setErrorMessage('La cantidad de cómputo debe ser mayor o igual a cero.');
      return;
    }

    const parsedHours = Number(standardLaborHours || '0');
    const parsedFactor = Number(conditioningFactor || '1');
    if (!Number.isFinite(parsedHours) || parsedHours < 0) {
      setErrorMessage('Las horas estándar de mano de obra deben ser mayores o iguales a cero.');
      return;
    }
    if (!Number.isFinite(parsedFactor) || parsedFactor < 0.1) {
      setErrorMessage('El factor condicionante debe ser mayor o igual a 0.10.');
      return;
    }

    setSaving(true);
    try {
      const updatedTree = editingItem
        ? await updateBudgetItem(projectId, versionId, editingItem.id, {
            code: code.trim() ? code.trim().toUpperCase() : null,
            name: name.trim(),
            unit: unit.trim(),
            quantity: parsedQuantity,
            technicalDescription: technicalDescription.trim(),
            laborTrade,
            crewComposition: crewComposition.trim(),
            standardLaborHoursPerUnit: parsedHours,
            laborConditioningFactor: parsedFactor,
          })
        : await createBudgetItem(projectId, versionId, parentSubChapter.id, {
            code: code.trim() ? code.trim().toUpperCase() : null,
            name: name.trim(),
            unit: unit.trim(),
            quantity: parsedQuantity,
            technicalDescription: technicalDescription.trim(),
            sortOrder: parentSubChapter.items.length + 1,
            laborTrade,
            crewComposition: crewComposition.trim(),
            standardLaborHoursPerUnit: parsedHours,
            laborConditioningFactor: parsedFactor,
          });
      onSaved(
        updatedTree,
        editingItem
          ? `Cómputo e ítem ${code || editingItem.code} recalculados en servidor.`
          : 'Ítem creado y agregado al cómputo.',
      );
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al guardar ítem.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <TechnicalModal
      title={editingItem ? 'Editar Cómputo e Ítem' : `Nuevo Ítem en ${parentSubChapter.code}`}
      code={editingItem ? editingItem.code : `${parentSubChapter.code}.XXX`}
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          <TechnicalButton type="submit" form="budget-item-form" variant="primary" disabled={saving}>
            {saving ? 'Recalculando...' : 'Guardar y recalcular'}
          </TechnicalButton>
        </>
      }
    >
      <form id="budget-item-form" className={styles.form} onSubmit={(e) => void handleSubmit(e)}>
        <div className={styles.rowTwo}>
          <FormField
            label="Código alfanumérico"
            htmlFor="bi-code"
            hint={`Formato ${parentSubChapter.code}.001`}
          >
            <TechnicalInput
              id="bi-code"
              mono
              value={code}
              onChange={(e) => setCode(e.target.value)}
              placeholder={`${parentSubChapter.code}.001`}
            />
          </FormField>
          <FormField label="Unidad de medida" htmlFor="bi-unit" required>
            <TechnicalSelect id="bi-unit" value={unit} onChange={(e) => setUnit(e.target.value)}>
              {CANONICAL_UNITS.map((u) => (
                <option key={u} value={u}>
                  {u}
                </option>
              ))}
            </TechnicalSelect>
          </FormField>
        </div>

        <FormField label="Descripción del ítem" htmlFor="bi-name" required>
          <TechnicalInput
            id="bi-name"
            value={name}
            onChange={(e) => setName(e.target.value)}
          />
        </FormField>

        <FormField
          label="Cantidad de cómputo (NUMERIC 18,4)"
          htmlFor="bi-qty"
          required
          hint="Entrada exacta de cómputo métrico; el subtotal se recalcula en el servidor."
        >
          <NumericInput
            id="bi-qty"
            value={quantity}
            onChange={setQuantity}
            maxDecimals={4}
            unit={unit}
          />
        </FormField>

        <div className={styles.rowTwo}>
          <FormField label="Gremio / Especialidad" htmlFor="bi-labor-trade">
            <TechnicalSelect
              id="bi-labor-trade"
              value={laborTrade}
              onChange={(e) => setLaborTrade(e.target.value)}
            >
              {LABOR_TRADES.map((trade) => (
                <option key={trade.code} value={trade.code}>
                  {trade.label}
                </option>
              ))}
            </TechnicalSelect>
          </FormField>
          <FormField label="Cuadrilla" htmlFor="bi-crew">
            <TechnicalInput
              id="bi-crew"
              value={crewComposition}
              onChange={(e) => setCrewComposition(e.target.value)}
              placeholder="Ej. 1 Oficial + 1 Ayudante"
            />
          </FormField>
        </div>

        <div className={styles.rowTwo}>
          <FormField label="Rendimiento MO (hs/u)" htmlFor="bi-std-hours">
            <NumericInput
              id="bi-std-hours"
              value={standardLaborHours}
              onChange={setStandardLaborHours}
              maxDecimals={6}
              unit={`hs/${unit}`}
            />
          </FormField>
          <FormField label="Factor condicionante" htmlFor="bi-cond-factor">
            <NumericInput
              id="bi-cond-factor"
              value={conditioningFactor}
              onChange={setConditioningFactor}
              maxDecimals={6}
            />
          </FormField>
        </div>

        <FormField label="Especificación técnica" htmlFor="bi-desc">
          <TechnicalTextarea
            id="bi-desc"
            value={technicalDescription}
            onChange={(e) => setTechnicalDescription(e.target.value)}
          />
        </FormField>

        {errorMessage ? (
          <div className={styles.errorBox} role="alert">
            {errorMessage}
          </div>
        ) : null}
      </form>
    </TechnicalModal>
  );
}
