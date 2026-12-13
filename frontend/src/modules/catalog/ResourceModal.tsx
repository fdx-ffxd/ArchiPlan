import { useState, type FormEvent } from 'react';
import { FormField } from '../../components/ui/FormField';
import { NumericInput } from '../../components/ui/NumericInput';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import { createCatalogResource, updateCatalogResource } from '../../services/catalogService';
import type { CatalogResource, CatalogResourceType } from '../../types/catalog';
import styles from './CatalogForm.module.css';

interface ResourceModalProps {
  scope: 'global' | 'tenant';
  editingResource: CatalogResource | null;
  onClose: () => void;
  onSaved: (message: string) => void;
}

export function ResourceModal({
  scope,
  editingResource,
  onClose,
  onSaved,
}: ResourceModalProps) {
  const [type, setType] = useState<CatalogResourceType>(editingResource?.type ?? 'Material');
  const [code, setCode] = useState(editingResource?.code ?? '');
  const [name, setName] = useState(editingResource?.name ?? '');
  const [unit, setUnit] = useState(editingResource?.unit ?? 'u');
  const [currencyCode, setCurrencyCode] = useState(editingResource?.currencyCode ?? 'ARS');
  const [unitPrice, setUnitPrice] = useState(
    editingResource ? editingResource.unitPrice.toFixed(4) : '0.0000',
  );
  const [effectiveDate, setEffectiveDate] = useState(
    editingResource?.effectiveDate ?? new Date().toISOString().slice(0, 10),
  );
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setErrorMessage(null);

    if (!name.trim() || !unit.trim()) {
      setErrorMessage('Nombre y unidad del insumo son obligatorios.');
      return;
    }

    const parsedPrice = Number(unitPrice);
    if (!Number.isFinite(parsedPrice) || parsedPrice < 0) {
      setErrorMessage('Ingrese un precio unitario válido mayor o igual a cero.');
      return;
    }

    setSaving(true);
    try {
      if (editingResource) {
        await updateCatalogResource(editingResource.id, {
          name: name.trim(),
          unit: unit.trim(),
          currencyCode: currencyCode.trim().toUpperCase(),
          unitPrice: parsedPrice,
          effectiveDate,
        });
        onSaved(`Insumo ${editingResource.code} actualizado.`);
      } else {
        const created = await createCatalogResource({
          scope,
          code: code.trim() ? code.trim().toUpperCase() : null,
          type,
          name: name.trim(),
          unit: unit.trim(),
          currencyCode: currencyCode.trim().toUpperCase(),
          unitPrice: parsedPrice,
          effectiveDate,
        });
        onSaved(`Insumo ${created.code} registrado en ámbito ${scope.toUpperCase()}.`);
      }
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al guardar el insumo.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <TechnicalModal
      title={editingResource ? `Editar Insumo ${editingResource.code}` : 'Nuevo Insumo'}
      code={editingResource ? editingResource.code : scope.toUpperCase()}
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          <TechnicalButton type="submit" form="resource-form" variant="primary" disabled={saving}>
            {saving ? 'Guardando...' : 'Guardar insumo'}
          </TechnicalButton>
        </>
      }
    >
      <form id="resource-form" className={styles.form} onSubmit={(e) => void handleSubmit(e)}>
        {!editingResource ? (
          <div className={styles.rowTwo}>
            <FormField label="Tipo de insumo" htmlFor="resource-type" required>
              <TechnicalSelect
                id="resource-type"
                value={type}
                onChange={(e) => setType(e.target.value as CatalogResourceType)}
              >
                <option value="Material">Material (MAT)</option>
                <option value="Labor">Mano de Obra (MO)</option>
                <option value="Equipment">Equipo / Herramienta (EQ)</option>
                <option value="Subcontract">Subcontrato (SC)</option>
              </TechnicalSelect>
            </FormField>

            <FormField label="Código (opcional)" htmlFor="resource-code" hint="Autogenerado si vacío.">
              <TechnicalInput
                id="resource-code"
                mono
                value={code}
                onChange={(e) => setCode(e.target.value)}
                placeholder="MAT-0100"
              />
            </FormField>
          </div>
        ) : null}

        <FormField label="Descripción del insumo" htmlFor="resource-name" required>
          <TechnicalInput
            id="resource-name"
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="Ej. Cemento Portland normal x 50 kg"
          />
        </FormField>

        <div className={styles.rowTwo}>
          <FormField label="Unidad" htmlFor="resource-unit" required>
            <TechnicalInput
              id="resource-unit"
              value={unit}
              onChange={(e) => setUnit(e.target.value)}
              placeholder="bolsa, m2, hh, hm"
            />
          </FormField>

          <FormField label="Moneda (ISO 3)" htmlFor="resource-currency" required>
            <TechnicalSelect
              id="resource-currency"
              value={currencyCode}
              onChange={(e) => setCurrencyCode(e.target.value)}
            >
              <option value="ARS">ARS</option>
              <option value="USD">USD</option>
            </TechnicalSelect>
          </FormField>
        </div>

        <div className={styles.rowTwo}>
          <FormField label="Precio unitario exacto" htmlFor="resource-price" required>
            <NumericInput
              id="resource-price"
              value={unitPrice}
              onChange={setUnitPrice}
              maxDecimals={4}
              prefix={currencyCode}
            />
          </FormField>

          <FormField label="Fecha de vigencia" htmlFor="resource-date" required>
            <TechnicalInput
              id="resource-date"
              type="date"
              mono
              value={effectiveDate}
              onChange={(e) => setEffectiveDate(e.target.value)}
            />
          </FormField>
        </div>

        {errorMessage ? (
          <div className={styles.errorBox} role="alert">
            {errorMessage}
          </div>
        ) : null}
      </form>
    </TechnicalModal>
  );
}
