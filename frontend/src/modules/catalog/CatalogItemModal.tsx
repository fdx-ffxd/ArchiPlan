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
  createCatalogItem,
  deleteCatalogItemResource,
  updateCatalogItem,
  upsertCatalogItemResource,
} from '../../services/catalogService';
import {
  CANONICAL_UNITS,
  LABOR_TRADES,
  type CatalogItem,
  type CatalogResource,
  type CatalogSubChapter,
} from '../../types/catalog';
import { formatNumber, formatPercent } from '../../utils/formatters';
import styles from './CatalogForm.module.css';

interface CatalogItemModalProps {
  parentSubChapter: CatalogSubChapter;
  editingItem: CatalogItem | null;
  availableResources: CatalogResource[];
  onClose: () => void;
  onSaved: (message: string) => void;
}

export function CatalogItemModal({
  parentSubChapter,
  editingItem,
  availableResources,
  onClose,
  onSaved,
}: CatalogItemModalProps) {
  const [code, setCode] = useState(editingItem?.code ?? '');
  const [name, setName] = useState(editingItem?.name ?? '');
  const [unit, setUnit] = useState(editingItem?.unit ?? 'm2');
  const [technicalDescription, setTechnicalDescription] = useState(
    editingItem?.technicalDescription ?? '',
  );
  const [laborTrade, setLaborTrade] = useState(editingItem?.laborTrade ?? 'ALBANILERIA');
  const [crewComposition, setCrewComposition] = useState(editingItem?.crewComposition ?? '');
  const [standardLaborHours, setStandardLaborHours] = useState(
    editingItem?.standardLaborHoursPerUnit !== undefined
      ? editingItem.standardLaborHoursPerUnit.toFixed(4)
      : '1.0000',
  );
  const [conditioningFactor, setConditioningFactor] = useState(
    editingItem?.laborConditioningFactor !== undefined
      ? editingItem.laborConditioningFactor.toFixed(4)
      : '1.0000',
  );
  const [laborConditioningNotes, setLaborConditioningNotes] = useState(
    editingItem?.laborConditioningNotes ?? '',
  );
  const [requiredEquipmentNotes, setRequiredEquipmentNotes] = useState(
    editingItem?.requiredEquipmentNotes ?? '',
  );
  const [apuLines, setApuLines] = useState(editingItem?.resources ?? []);

  const [selectedResourceId, setSelectedResourceId] = useState(availableResources[0]?.id ?? '');
  const [yieldValue, setYieldValue] = useState('1.000000');
  const [wasteValue, setWasteValue] = useState('5.0000');

  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);

    if (!name.trim() || !unit.trim()) {
      setErrorMessage('Nombre y unidad de medida son obligatorios.');
      return;
    }

    const parsedHours = Number(standardLaborHours || '0');
    const parsedFactor = Number(conditioningFactor || '1');
    if (!Number.isFinite(parsedHours) || parsedHours < 0) {
      setErrorMessage('Las horas estándar de mano de obra deben ser mayores o iguales a cero.');
      return;
    }
    if (!Number.isFinite(parsedFactor) || parsedFactor < 0.1) {
      setErrorMessage('El factor de condicionamiento debe ser mayor o igual a 0.10.');
      return;
    }

    setSaving(true);
    try {
      if (editingItem) {
        await updateCatalogItem(editingItem.id, {
          name: name.trim(),
          unit: unit.trim(),
          technicalDescription: technicalDescription.trim(),
          sortOrder: editingItem.sortOrder,
          laborTrade,
          crewComposition: crewComposition.trim(),
          standardLaborHoursPerUnit: parsedHours,
          laborConditioningFactor: parsedFactor,
          laborConditioningNotes: laborConditioningNotes.trim(),
          requiredEquipmentNotes: requiredEquipmentNotes.trim(),
        });
        onSaved(`Ítem ${editingItem.code} actualizado.`);
      } else {
        const created = await createCatalogItem({
          subChapterId: parentSubChapter.id,
          code: code.trim() ? code.trim().toUpperCase() : null,
          name: name.trim(),
          unit: unit.trim(),
          technicalDescription: technicalDescription.trim(),
          sortOrder: parentSubChapter.items.length + 1,
          laborTrade,
          crewComposition: crewComposition.trim(),
          standardLaborHoursPerUnit: parsedHours,
          laborConditioningFactor: parsedFactor,
          laborConditioningNotes: laborConditioningNotes.trim(),
          requiredEquipmentNotes: requiredEquipmentNotes.trim(),
        });
        onSaved(`Ítem ${created.code} creado correctamente.`);
      }
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al guardar el ítem.');
    } finally {
      setSaving(false);
    }
  };

  const handleAddApuLine = async () => {
    if (!editingItem || !selectedResourceId) {
      return;
    }
    setErrorMessage(null);
    const parsedYield = Number(yieldValue);
    const parsedWaste = Number(wasteValue || '0');
    if (!Number.isFinite(parsedYield) || parsedYield <= 0) {
      setErrorMessage('El rendimiento debe ser mayor a cero.');
      return;
    }

    setSaving(true);
    try {
      const updated = await upsertCatalogItemResource(editingItem.id, {
        catalogResourceId: selectedResourceId,
        yield: parsedYield,
        wastePercentage: parsedWaste,
      });
      setApuLines((prev) => {
        const idx = prev.findIndex((x) => x.catalogResourceId === updated.catalogResourceId);
        if (idx >= 0) {
          const clone = [...prev];
          clone[idx] = updated;
          return clone;
        }
        return [...prev, updated];
      });
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al vincular insumo.');
    } finally {
      setSaving(false);
    }
  };

  const handleRemoveApuLine = async (lineId: string) => {
    if (!editingItem) {
      return;
    }
    setSaving(true);
    try {
      await deleteCatalogItemResource(editingItem.id, lineId);
      setApuLines((prev) => prev.filter((x) => x.id !== lineId));
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al quitar insumo.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <TechnicalModal
      title={editingItem ? `Editar Ítem ${editingItem.code}` : `Nuevo Ítem en ${parentSubChapter.code}`}
      code={editingItem ? editingItem.code : `${parentSubChapter.code}.XXX`}
      size="lg"
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          <TechnicalButton type="submit" form="catalog-item-form" variant="primary" disabled={saving}>
            {saving ? 'Guardando...' : 'Guardar ítem'}
          </TechnicalButton>
        </>
      }
    >
      <form id="catalog-item-form" className={styles.form} onSubmit={(e) => void handleSubmit(e)}>
        <div className={styles.rowTwo}>
          {!editingItem ? (
            <FormField
              label="Código (opcional)"
              htmlFor="item-code"
              hint={`Ej. ${parentSubChapter.code}.002`}
            >
              <TechnicalInput
                id="item-code"
                mono
                value={code}
                onChange={(e) => setCode(e.target.value)}
                placeholder={`${parentSubChapter.code}.002`}
              />
            </FormField>
          ) : null}

          <FormField label="Unidad de medida" htmlFor="item-unit" required>
            <TechnicalSelect
              id="item-unit"
              value={unit}
              onChange={(e) => setUnit(e.target.value)}
            >
              {CANONICAL_UNITS.map((u) => (
                <option key={u} value={u}>
                  {u}
                </option>
              ))}
            </TechnicalSelect>
          </FormField>
        </div>

        <FormField label="Nombre técnico del ítem" htmlFor="item-name" required>
          <TechnicalInput
            id="item-name"
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="Ej. Mampostería de bloque de hormigón 19 cm"
          />
        </FormField>

        <FormField label="Especificación técnica" htmlFor="item-description">
          <TechnicalTextarea
            id="item-description"
            value={technicalDescription}
            onChange={(e) => setTechnicalDescription(e.target.value)}
          />
        </FormField>

        <div className={styles.subSection}>
          <h3 className={styles.subTitle}>Condicionantes de Mano de Obra y Equipos</h3>

          <div className={styles.rowTwo}>
            <FormField label="Gremio / Especialidad" htmlFor="item-labor-trade" required>
              <TechnicalSelect
                id="item-labor-trade"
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

            <FormField label="Composición de cuadrilla" htmlFor="item-crew">
              <TechnicalInput
                id="item-crew"
                value={crewComposition}
                onChange={(e) => setCrewComposition(e.target.value)}
                placeholder="Ej. 1 Oficial + 1 Ayudante"
              />
            </FormField>
          </div>

          <div className={styles.rowTwo}>
            <FormField label="Rendimiento base MO (hs/u)" htmlFor="item-std-hours">
              <NumericInput
                id="item-std-hours"
                value={standardLaborHours}
                onChange={setStandardLaborHours}
                maxDecimals={6}
                unit={`hs/${unit}`}
              />
            </FormField>

            <FormField
              label="Factor condicionante"
              htmlFor="item-cond-factor"
              hint={`Efectivo: ${formatNumber(Number(standardLaborHours || '0') * Number(conditioningFactor || '1'), 4)} hs/${unit}`}
            >
              <NumericInput
                id="item-cond-factor"
                value={conditioningFactor}
                onChange={setConditioningFactor}
                maxDecimals={6}
              />
            </FormField>
          </div>

          <FormField label="Notas de condicionamiento MO" htmlFor="item-cond-notes">
            <TechnicalTextarea
              id="item-cond-notes"
              value={laborConditioningNotes}
              onChange={(e) => setLaborConditioningNotes(e.target.value)}
              placeholder="Altura, acceso, andamios, matriculación obligatoria..."
            />
          </FormField>

          <FormField label="Equipamiento y herramientas requeridas" htmlFor="item-equip-notes">
            <TechnicalTextarea
              id="item-equip-notes"
              value={requiredEquipmentNotes}
              onChange={(e) => setRequiredEquipmentNotes(e.target.value)}
              placeholder="Hormigonera, nivel láser, andamio tubular..."
            />
          </FormField>
        </div>

        {editingItem ? (
          <div className={styles.subSection}>
            <h3 className={styles.subTitle}>Composición APU Maestro ({apuLines.length} insumos)</h3>
            {apuLines.map((line) => (
              <div key={line.id} className={styles.apuRow}>
                <div>
                  <span className={styles.apuMeta}>{line.resourceCode}</span> — {line.resourceName} (
                  <span className={styles.apuMeta}>
                    Rend: {formatNumber(line.yield, 6)} · Desp: {formatPercent(line.wastePercentage)}
                  </span>
                  )
                </div>
                <TechnicalButton
                  variant="danger"
                  size="sm"
                  disabled={saving}
                  onClick={() => void handleRemoveApuLine(line.id)}
                >
                  Quitar
                </TechnicalButton>
              </div>
            ))}

            <FormField label="Agregar / actualizar insumo en APU" htmlFor="apu-resource-select">
              <TechnicalSelect
                id="apu-resource-select"
                value={selectedResourceId}
                onChange={(e) => setSelectedResourceId(e.target.value)}
              >
                {availableResources.map((res) => (
                  <option key={res.id} value={res.id}>
                    {res.code} — {res.name} ({res.unit})
                  </option>
                ))}
              </TechnicalSelect>
            </FormField>

            <div className={styles.rowTwo}>
              <FormField label="Consumo / Rendimiento" htmlFor="apu-yield">
                <NumericInput
                  id="apu-yield"
                  value={yieldValue}
                  onChange={setYieldValue}
                  maxDecimals={6}
                />
              </FormField>
              <FormField label="Desperdicio teórico (%)" htmlFor="apu-waste">
                <NumericInput
                  id="apu-waste"
                  value={wasteValue}
                  onChange={setWasteValue}
                  maxDecimals={4}
                  unit="%"
                />
              </FormField>
            </div>

            <TechnicalButton
              variant="secondary"
              size="md"
              disabled={saving || !selectedResourceId}
              onClick={() => void handleAddApuLine()}
            >
              Vincular insumo al APU
            </TechnicalButton>
          </div>
        ) : null}

        {errorMessage ? (
          <div className={styles.errorBox} role="alert">
            {errorMessage}
          </div>
        ) : null}
      </form>
    </TechnicalModal>
  );
}
