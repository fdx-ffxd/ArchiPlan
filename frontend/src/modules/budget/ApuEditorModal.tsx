import { useEffect, useState } from 'react';
import { FormField } from '../../components/ui/FormField';
import { NumericInput } from '../../components/ui/NumericInput';
import { SegmentedControl } from '../../components/ui/SegmentedControl';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { TechnicalTextarea } from '../../components/ui/TechnicalTextarea';
import { ApiError } from '../../services/apiClient';
import {
  addBudgetItemResource,
  deleteBudgetItemResource,
  syncBudgetItemLaborHours,
  updateBudgetItem,
  updateBudgetItemResource,
} from '../../services/budgetService';
import { fetchCatalogResources } from '../../services/catalogService';
import type {
  CalculatedApuLine,
  CalculatedBudgetTree,
  CalculatedItem,
} from '../../types/budget';
import {
  getLaborTradeLabel,
  LABOR_TRADES,
  type CatalogResource,
  type CatalogResourceType,
} from '../../types/catalog';
import { formatMoney, formatNumber, formatPercent } from '../../utils/formatters';
import formStyles from './BudgetForm.module.css';
import styles from './ApuEditorModal.module.css';

const RESOURCE_SECTIONS: {
  type: CatalogResourceType;
  code: string;
  label: string;
}[] = [
  { type: 'Material', code: 'MAT', label: 'Materiales' },
  { type: 'Labor', code: 'MO', label: 'Mano de Obra' },
  { type: 'Equipment', code: 'EQ', label: 'Equipos y Herramientas' },
  { type: 'Subcontract', code: 'SC', label: 'Subcontratos' },
];

interface ApuEditorModalProps {
  projectId: string;
  versionId: string;
  baseCurrencyCode: string;
  isDraft: boolean;
  item: CalculatedItem;
  onClose: () => void;
  onTreeUpdated: (tree: CalculatedBudgetTree, message: string) => void;
}

export function ApuEditorModal({
  projectId,
  versionId,
  baseCurrencyCode,
  isDraft,
  item,
  onClose,
  onTreeUpdated,
}: ApuEditorModalProps) {
  const [catalogResources, setCatalogResources] = useState<CatalogResource[]>([]);
  const [sourceMode, setSourceMode] = useState<'catalog' | 'manual'>('catalog');
  const [editingLine, setEditingLine] = useState<CalculatedApuLine | null>(null);

  const [selectedCatalogId, setSelectedCatalogId] = useState('');
  const [manualCode, setManualCode] = useState('');
  const [manualType, setManualType] = useState<CatalogResourceType>('Material');
  const [resourceName, setResourceName] = useState('');
  const [unit, setUnit] = useState('u');
  const [unitPrice, setUnitPrice] = useState('0.0000');
  const [consumption, setConsumption] = useState('1.000000');
  const [wastePercent, setWastePercent] = useState('5.0000');

  const [busy, setBusy] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const [laborTrade, setLaborTrade] = useState(item.laborTrade ?? 'ALBANILERIA');
  const [crewComposition, setCrewComposition] = useState(item.crewComposition ?? '');
  const [standardLaborHours, setStandardLaborHours] = useState(
    (item.standardLaborHoursPerUnit ?? 0).toFixed(4),
  );
  const [conditioningFactor, setConditioningFactor] = useState(
    (item.laborConditioningFactor ?? 1).toFixed(4),
  );
  const [laborConditioningNotes, setLaborConditioningNotes] = useState(
    item.laborConditioningNotes ?? '',
  );
  const [requiredEquipmentNotes, setRequiredEquipmentNotes] = useState(
    item.requiredEquipmentNotes ?? '',
  );
  const [targetLaborLineId, setTargetLaborLineId] = useState<string>('');

  const laborLines = item.lines.filter((l) => l.resourceType === 'Labor');

  useEffect(() => {
    setLaborTrade(item.laborTrade ?? 'ALBANILERIA');
    setCrewComposition(item.crewComposition ?? '');
    setStandardLaborHours((item.standardLaborHoursPerUnit ?? 0).toFixed(4));
    setConditioningFactor((item.laborConditioningFactor ?? 1).toFixed(4));
    setLaborConditioningNotes(item.laborConditioningNotes ?? '');
    setRequiredEquipmentNotes(item.requiredEquipmentNotes ?? '');
  }, [
    item.id,
    item.laborTrade,
    item.crewComposition,
    item.standardLaborHoursPerUnit,
    item.laborConditioningFactor,
    item.laborConditioningNotes,
    item.requiredEquipmentNotes,
  ]);

  useEffect(() => {
    const currentLaborLines = item.lines.filter((l) => l.resourceType === 'Labor');
    setTargetLaborLineId((prev) => {
      if (prev && currentLaborLines.some((l) => l.id === prev)) {
        return prev;
      }
      return currentLaborLines[0]?.id ?? '';
    });
  }, [item.lines]);

  useEffect(() => {
    void fetchCatalogResources()
      .then((list) => {
        setCatalogResources(list);
        if (list.length > 0) {
          setSelectedCatalogId(list[0].id);
          setUnitPrice(list[0].unitPrice.toFixed(4));
        }
      })
      .catch(() => undefined);
  }, []);

  const handleCatalogSelectionChange = (id: string) => {
    setSelectedCatalogId(id);
    const chosen = catalogResources.find((r) => r.id === id);
    if (chosen) {
      setUnitPrice(chosen.unitPrice.toFixed(4));
    }
  };

  const startEditLine = (line: CalculatedApuLine) => {
    setEditingLine(line);
    setResourceName(line.resourceName);
    setUnit(line.unit);
    setUnitPrice(line.unitPriceInBaseCurrency.toFixed(4));
    setConsumption(line.consumptionPerUnit.toFixed(6));
    setWastePercent(line.theoreticalWastePercent.toFixed(4));
    setErrorMessage(null);
  };

  const resetForm = () => {
    setEditingLine(null);
    setManualCode('');
    setResourceName('');
    setUnit('u');
    setConsumption('1.000000');
    setWastePercent('5.0000');
    const first = catalogResources[0];
    if (first) {
      setSelectedCatalogId(first.id);
      setUnitPrice(first.unitPrice.toFixed(4));
    }
  };

  const handleSubmitLine = async () => {
    setErrorMessage(null);
    const parsedConsumption = Number(consumption || '0');
    const parsedWaste = Number(wastePercent || '0');
    const parsedPrice = Number(unitPrice || '0');

    if (!Number.isFinite(parsedConsumption) || parsedConsumption <= 0) {
      setErrorMessage('El rendimiento / consumo unitario debe ser mayor a cero.');
      return;
    }

    setBusy(true);
    try {
      let updatedTree: CalculatedBudgetTree;
      if (editingLine) {
        updatedTree = await updateBudgetItemResource(
          projectId,
          versionId,
          item.id,
          editingLine.id,
          {
            resourceName: resourceName.trim(),
            unit: unit.trim(),
            currencyCode: editingLine.currencyCode,
            unitPrice: parsedPrice,
            yield: parsedConsumption,
            wastePercentage: parsedWaste,
          },
        );
        onTreeUpdated(updatedTree, `Insumo ${editingLine.resourceCode} recalculado en el APU.`);
        resetForm();
      } else if (sourceMode === 'catalog') {
        if (!selectedCatalogId) {
          setErrorMessage('Seleccione un insumo de la Biblioteca Maestra.');
          return;
        }
        updatedTree = await addBudgetItemResource(projectId, versionId, item.id, {
          catalogResourceId: selectedCatalogId,
          resourceCode: null,
          resourceType: null,
          resourceName: null,
          unit: null,
          currencyCode: baseCurrencyCode,
          unitPrice: parsedPrice,
          consumptionPerUnit: parsedConsumption,
          theoreticalWastePercent: parsedWaste,
        });
        onTreeUpdated(updatedTree, 'Insumo de catálogo incorporado y APU recalculado.');
        resetForm();
      } else {
        if (!resourceName.trim() || !unit.trim()) {
          setErrorMessage('Descripción y unidad son obligatorias en carga manual.');
          return;
        }
        updatedTree = await addBudgetItemResource(projectId, versionId, item.id, {
          catalogResourceId: null,
          resourceCode: manualCode.trim() ? manualCode.trim().toUpperCase() : null,
          resourceType: manualType,
          resourceName: resourceName.trim(),
          unit: unit.trim(),
          currencyCode: baseCurrencyCode,
          unitPrice: parsedPrice,
          consumptionPerUnit: parsedConsumption,
          theoreticalWastePercent: parsedWaste,
        });
        onTreeUpdated(updatedTree, 'Insumo manual incorporado y APU recalculado.');
        resetForm();
      }
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al actualizar APU.');
    } finally {
      setBusy(false);
    }
  };

  const handleDeleteLine = async (line: CalculatedApuLine) => {
    setBusy(true);
    setErrorMessage(null);
    try {
      const updatedTree = await deleteBudgetItemResource(projectId, versionId, item.id, line.id);
      onTreeUpdated(updatedTree, `Insumo ${line.resourceCode} eliminado del APU.`);
      if (editingLine?.id === line.id) {
        resetForm();
      }
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al eliminar insumo.');
    } finally {
      setBusy(false);
    }
  };

  const handleSaveConditioning = async (): Promise<boolean> => {
    setErrorMessage(null);
    const parsedHours = Number(standardLaborHours || '0');
    const parsedFactor = Number(conditioningFactor || '1');
    if (!Number.isFinite(parsedHours) || parsedHours < 0) {
      setErrorMessage('Las horas estándar de MO deben ser mayores o iguales a cero.');
      return false;
    }
    if (!Number.isFinite(parsedFactor) || parsedFactor < 0.1) {
      setErrorMessage('El factor de condicionamiento debe ser mayor o igual a 0.10.');
      return false;
    }

    setBusy(true);
    try {
      const updated = await updateBudgetItem(projectId, versionId, item.id, {
        code: item.code,
        name: item.name,
        unit: item.unit,
        quantity: item.takeoffQuantity,
        technicalDescription: item.technicalDescription,
        sourceReferenceCode: item.sourceReferenceCode ?? null,
        laborTrade,
        crewComposition: crewComposition.trim(),
        standardLaborHoursPerUnit: parsedHours,
        laborConditioningFactor: parsedFactor,
        laborConditioningNotes: laborConditioningNotes.trim(),
        requiredEquipmentNotes: requiredEquipmentNotes.trim(),
      });
      onTreeUpdated(updated, `Condicionantes de mano de obra guardados en ${item.code}.`);
      return true;
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError
          ? error.message
          : 'Error al guardar condicionantes de mano de obra.',
      );
      return false;
    } finally {
      setBusy(false);
    }
  };

  const handleApplyLaborToMo = async () => {
    const saved = await handleSaveConditioning();
    if (!saved) {
      return;
    }

    setBusy(true);
    setErrorMessage(null);
    try {
      const updated = await syncBudgetItemLaborHours(
        projectId,
        versionId,
        item.id,
        targetLaborLineId || null,
      );
      onTreeUpdated(
        updated,
        `Rendimiento efectivo aplicado a la línea de Mano de Obra en ${item.code}.`,
      );
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError
          ? error.message
          : 'No fue posible aplicar el rendimiento a la línea de Mano de Obra.',
      );
    } finally {
      setBusy(false);
    }
  };

  const effectiveLaborHoursPreview =
    Number(standardLaborHours || '0') * Number(conditioningFactor || '1');

  const subtotalForType = (type: CatalogResourceType) => {
    switch (type) {
      case 'Material':
        return item.materialsUnitCost;
      case 'Labor':
        return item.laborUnitCost;
      case 'Equipment':
        return item.equipmentUnitCost;
      case 'Subcontract':
        return item.subcontractUnitCost;
    }
  };

  return (
    <TechnicalModal
      title={`Análisis de Precios Unitarios (APU) · ${item.name}`}
      code={item.code}
      size="lg"
      onClose={onClose}
      footer={
        <TechnicalButton variant="primary" onClick={onClose}>
          Cerrar APU
        </TechnicalButton>
      }
    >
      <div className={styles.container}>
        <div className={styles.summaryStrip} aria-label="Resumen APU confirmado por servidor">
          <div className={styles.summaryCell}>
            <span className={styles.summaryLabel}>Materiales</span>
            <span className={styles.summaryValue}>{formatNumber(item.materialsUnitCost, 4)}</span>
          </div>
          <div className={styles.summaryCell}>
            <span className={styles.summaryLabel}>Mano de Obra</span>
            <span className={styles.summaryValue}>{formatNumber(item.laborUnitCost, 4)}</span>
          </div>
          <div className={styles.summaryCell}>
            <span className={styles.summaryLabel}>Equipos</span>
            <span className={styles.summaryValue}>{formatNumber(item.equipmentUnitCost, 4)}</span>
          </div>
          <div className={styles.summaryCell}>
            <span className={styles.summaryLabel}>Subcontratos</span>
            <span className={styles.summaryValue}>{formatNumber(item.subcontractUnitCost, 4)}</span>
          </div>
          <div className={styles.summaryCell}>
            <span className={styles.summaryLabel}>PU Directo ({item.unit})</span>
            <span className={styles.summaryValue}>
              {formatMoney(item.itemDirectUnitCost, baseCurrencyCode, 4)}
            </span>
          </div>
          <div className={styles.summaryCell}>
            <span className={styles.summaryLabel}>Subtotal ({formatNumber(item.takeoffQuantity)})</span>
            <span className={styles.summaryValue}>
              {formatMoney(item.itemDirectTotal, baseCurrencyCode)}
            </span>
          </div>
        </div>

        <section
          className={styles.groupCard}
          aria-label="Condicionantes de Mano de Obra y Equipos"
        >
          <div className={styles.groupHeader}>
            <h3 className={styles.groupTitle}>Condicionantes de Mano de Obra y Equipos</h3>
            <span className={styles.groupSubtotal}>
              Rend. efectivo: {formatNumber(effectiveLaborHoursPreview, 4)} hs/{item.unit}
            </span>
          </div>
          <div className={styles.conditioningBody}>
            {isDraft ? (
              <>
                <div className={formStyles.rowTwo}>
                  <FormField label="Gremio / Especialidad" htmlFor="apu-labor-trade">
                    <TechnicalSelect
                      id="apu-labor-trade"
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
                  <FormField label="Composición de cuadrilla" htmlFor="apu-crew">
                    <TechnicalInput
                      id="apu-crew"
                      value={crewComposition}
                      onChange={(e) => setCrewComposition(e.target.value)}
                      placeholder="Ej. 1 Oficial + 1 Ayudante"
                    />
                  </FormField>
                </div>

                <div className={styles.rowThree}>
                  <FormField label="Horas base MO (hs/u)" htmlFor="apu-std-hours">
                    <NumericInput
                      id="apu-std-hours"
                      value={standardLaborHours}
                      onChange={setStandardLaborHours}
                      maxDecimals={6}
                      unit={`hs/${item.unit}`}
                    />
                  </FormField>
                  <FormField label="Factor condicionante" htmlFor="apu-cond-factor">
                    <NumericInput
                      id="apu-cond-factor"
                      value={conditioningFactor}
                      onChange={setConditioningFactor}
                      maxDecimals={6}
                    />
                  </FormField>
                  {laborLines.length > 1 ? (
                    <FormField label="Línea MO destino" htmlFor="apu-mo-target">
                      <TechnicalSelect
                        id="apu-mo-target"
                        value={targetLaborLineId}
                        onChange={(e) => setTargetLaborLineId(e.target.value)}
                      >
                        {laborLines.map((line) => (
                          <option key={line.id} value={line.id}>
                            {line.resourceCode} · {line.resourceName}
                          </option>
                        ))}
                      </TechnicalSelect>
                    </FormField>
                  ) : (
                    <div className={styles.effectiveReadout}>
                      <span className={styles.summaryLabel}>Efectivo calculado</span>
                      <span className={styles.summaryValue}>
                        {formatNumber(effectiveLaborHoursPreview, 4)} hs/{item.unit}
                      </span>
                    </div>
                  )}
                </div>

                <div className={formStyles.rowTwo}>
                  <FormField label="Condicionantes de mano de obra" htmlFor="apu-cond-notes">
                    <TechnicalTextarea
                      id="apu-cond-notes"
                      value={laborConditioningNotes}
                      onChange={(e) => setLaborConditioningNotes(e.target.value)}
                      placeholder="Trabajo en altura, acceso, matriculación..."
                    />
                  </FormField>
                  <FormField label="Equipos / herramientas requeridas" htmlFor="apu-equip-notes">
                    <TechnicalTextarea
                      id="apu-equip-notes"
                      value={requiredEquipmentNotes}
                      onChange={(e) => setRequiredEquipmentNotes(e.target.value)}
                      placeholder="Andamios, hormigonera, nivel láser..."
                    />
                  </FormField>
                </div>

                <div className={styles.editorActions}>
                  <TechnicalButton
                    variant="secondary"
                    size="sm"
                    disabled={busy}
                    onClick={() => void handleSaveConditioning()}
                  >
                    Guardar condicionantes
                  </TechnicalButton>
                  <TechnicalButton
                    variant="secondary"
                    size="sm"
                    disabled={busy || laborLines.length === 0 || effectiveLaborHoursPreview <= 0}
                    title={
                      laborLines.length === 0
                        ? 'Agregue primero una línea de Mano de Obra (MO) al APU'
                        : 'Traslada las horas efectivas (hs/u × factor) a la línea de Mano de Obra'
                    }
                    onClick={() => void handleApplyLaborToMo()}
                  >
                    Aplicar rendimiento a MO
                  </TechnicalButton>
                </div>
              </>
            ) : (
              <div className={styles.readOnlyConditioning}>
                <div>
                  <strong>Gremio:</strong> {getLaborTradeLabel(item.laborTrade)} ·{' '}
                  <strong>Cuadrilla:</strong> {item.crewComposition || '—'} ·{' '}
                  <span className={styles.mono}>
                    {formatNumber(item.standardLaborHoursPerUnit ?? 0, 4)} ×{' '}
                    {formatNumber(item.laborConditioningFactor ?? 1, 4)} ={' '}
                    {formatNumber(item.effectiveLaborHoursPerUnit ?? 0, 4)} hs/{item.unit}
                  </span>
                </div>
                {item.laborConditioningNotes ? (
                  <div>
                    <strong>Condicionantes:</strong> {item.laborConditioningNotes}
                  </div>
                ) : null}
                {item.requiredEquipmentNotes ? (
                  <div>
                    <strong>Equipos:</strong> {item.requiredEquipmentNotes}
                  </div>
                ) : null}
              </div>
            )}
          </div>
        </section>

        {RESOURCE_SECTIONS.map((section) => {
          const sectionLines = item.lines.filter((l) => l.resourceType === section.type);
          return (
            <section key={section.type} className={styles.groupCard}>
              <div className={styles.groupHeader}>
                <h3 className={styles.groupTitle}>
                  {section.code} · {section.label} ({sectionLines.length})
                </h3>
                <span className={styles.groupSubtotal}>
                  {formatMoney(subtotalForType(section.type), baseCurrencyCode, 4)}
                </span>
              </div>
              <div className={styles.groupBody}>
                {sectionLines.length === 0 ? (
                  <span className={styles.emptyLine}>Sin insumos cargados en esta categoría.</span>
                ) : (
                  sectionLines.map((line) => (
                    <div key={line.id} className={styles.lineRow}>
                      <div className={styles.lineMain}>
                        <span>
                          <strong className={styles.mono}>{line.resourceCode}</strong> ·{' '}
                          {line.resourceName} ({line.unit})
                        </span>
                        <span className={styles.mono}>
                          Cons: {formatNumber(line.consumptionPerUnit, 6)} · Desp:{' '}
                          {formatPercent(line.theoreticalWastePercent)} · Q.Ef:{' '}
                          {formatNumber(line.effectiveQuantity, 6)} · PU:{' '}
                          {formatNumber(line.unitPriceInBaseCurrency, 4)} · Costo:{' '}
                          {formatNumber(line.lineDirectCost, 4)}
                        </span>
                      </div>
                      {isDraft ? (
                        <div className={styles.lineActions}>
                          <TechnicalButton
                            variant="secondary"
                            size="sm"
                            onClick={() => startEditLine(line)}
                          >
                            Editar
                          </TechnicalButton>
                          <TechnicalButton
                            variant="danger"
                            size="sm"
                            disabled={busy}
                            onClick={() => void handleDeleteLine(line)}
                          >
                            Quitar
                          </TechnicalButton>
                        </div>
                      ) : null}
                    </div>
                  ))
                )}
              </div>
            </section>
          );
        })}

        {isDraft ? (
          <div className={styles.editorBox}>
            <div className={styles.editorHeader}>
              <strong className={styles.editorTitle}>
                {editingLine
                  ? `Editando insumo ${editingLine.resourceCode}`
                  : 'Incorporar insumo al APU'}
              </strong>

              {!editingLine ? (
                <SegmentedControl
                  ariaLabel="Origen del insumo"
                  value={sourceMode}
                  onChange={setSourceMode}
                  options={[
                    { value: 'catalog', label: 'Desde Biblioteca Maestra' },
                    { value: 'manual', label: 'Carga manual puntual' },
                  ]}
                />
              ) : null}
            </div>

            {!editingLine && sourceMode === 'catalog' ? (
              <FormField label="Insumo del catálogo" htmlFor="apu-cat-select">
                <TechnicalSelect
                  id="apu-cat-select"
                  value={selectedCatalogId}
                  onChange={(e) => handleCatalogSelectionChange(e.target.value)}
                >
                  {catalogResources.map((res) => (
                    <option key={res.id} value={res.id}>
                      {res.code} — {res.name} ({res.unit} · {formatMoney(res.unitPrice, res.currencyCode)})
                    </option>
                  ))}
                </TechnicalSelect>
              </FormField>
            ) : (
              <>
                {!editingLine ? (
                  <div className={formStyles.rowTwo}>
                    <FormField label="Tipo de insumo" htmlFor="apu-man-type">
                      <TechnicalSelect
                        id="apu-man-type"
                        value={manualType}
                        onChange={(e) => setManualType(e.target.value as CatalogResourceType)}
                      >
                        <option value="Material">Material (MAT)</option>
                        <option value="Labor">Mano de Obra (MO)</option>
                        <option value="Equipment">Equipo (EQ)</option>
                        <option value="Subcontract">Subcontrato (SC)</option>
                      </TechnicalSelect>
                    </FormField>
                    <FormField label="Código (opcional)" htmlFor="apu-man-code">
                      <TechnicalInput
                        id="apu-man-code"
                        mono
                        value={manualCode}
                        onChange={(e) => setManualCode(e.target.value)}
                        placeholder="Ej. MAT-0500"
                      />
                    </FormField>
                  </div>
                ) : null}

                <div className={formStyles.rowTwo}>
                  <FormField label="Descripción del insumo" htmlFor="apu-res-name" required>
                    <TechnicalInput
                      id="apu-res-name"
                      value={resourceName}
                      onChange={(e) => setResourceName(e.target.value)}
                    />
                  </FormField>
                  <FormField label="Unidad" htmlFor="apu-res-unit" required>
                    <TechnicalInput
                      id="apu-res-unit"
                      value={unit}
                      onChange={(e) => setUnit(e.target.value)}
                    />
                  </FormField>
                </div>
              </>
            )}

            <div className={styles.rowThree}>
              <FormField label="Rendimiento" htmlFor="apu-cons">
                <NumericInput
                  id="apu-cons"
                  value={consumption}
                  onChange={setConsumption}
                  maxDecimals={6}
                />
              </FormField>
              <FormField label="Desperdicio (%)" htmlFor="apu-waste">
                <NumericInput
                  id="apu-waste"
                  value={wastePercent}
                  onChange={setWastePercent}
                  maxDecimals={4}
                  unit="%"
                />
              </FormField>
              <FormField label="Precio unitario" htmlFor="apu-price">
                <NumericInput
                  id="apu-price"
                  value={unitPrice}
                  onChange={setUnitPrice}
                  maxDecimals={4}
                  prefix={baseCurrencyCode}
                />
              </FormField>
            </div>

            {errorMessage ? (
              <div className={formStyles.errorBox} role="alert">
                {errorMessage}
              </div>
            ) : null}

            <div className={styles.editorActions}>
              {editingLine ? (
                <TechnicalButton variant="secondary" onClick={resetForm}>
                  Cancelar edición
                </TechnicalButton>
              ) : null}
              <TechnicalButton
                variant="primary"
                disabled={busy}
                onClick={() => void handleSubmitLine()}
              >
                {busy
                  ? 'Calculando...'
                  : editingLine
                    ? 'Guardar línea APU'
                    : 'Agregar al APU'}
              </TechnicalButton>
            </div>
          </div>
        ) : null}
      </div>
    </TechnicalModal>
  );
}
