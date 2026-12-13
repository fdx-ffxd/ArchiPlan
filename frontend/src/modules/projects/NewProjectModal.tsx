import { useEffect, useState } from 'react';
import { FormField } from '../../components/ui/FormField';
import { NumericInput } from '../../components/ui/NumericInput';
import { SegmentedControl } from '../../components/ui/SegmentedControl';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCheckbox } from '../../components/ui/TechnicalCheckbox';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { TechnicalTextarea } from '../../components/ui/TechnicalTextarea';
import { ApiError } from '../../services/apiClient';
import { fetchCatalogTemplates } from '../../services/catalogService';
import { createProject, fetchStudioProfile } from '../../services/projectService';
import type { CatalogTemplateSummary } from '../../types/catalog';
import type { ProjectDetail } from '../../types/projects';
import styles from './ProjectForm.module.css';

type ProjectStructureMode = 'empty' | 'clone';

interface NewProjectModalProps {
  onClose: () => void;
  onCreated: (project: ProjectDetail, options?: { openInBudget: boolean }) => void;
}

export function NewProjectModal({ onClose, onCreated }: NewProjectModalProps) {
  const [step, setStep] = useState<1 | 2 | 3>(1);
  const [structureMode, setStructureMode] = useState<ProjectStructureMode>('empty');
  const [templates, setTemplates] = useState<CatalogTemplateSummary[]>([]);
  const [selectedPresetIds, setSelectedPresetIds] = useState<string[]>([]);

  const [name, setName] = useState('');
  const [location, setLocation] = useState('');
  const [coveredArea, setCoveredArea] = useState('150.0000');
  const [semiCoveredArea, setSemiCoveredArea] = useState('25.0000');
  const [baseCurrency, setBaseCurrency] = useState('ARS');
  const [secondaryCurrency, setSecondaryCurrency] = useState('USD');

  const [clientName, setClientName] = useState('');
  const [clientTaxId, setClientTaxId] = useState('');
  const [clientAddress, setClientAddress] = useState('');
  const [clientContact, setClientContact] = useState('');
  const [executionTermDays, setExecutionTermDays] = useState('180');
  const [offerValidityDays, setOfferValidityDays] = useState('30');
  const [paymentTerms, setPaymentTerms] = useState('');
  const [exclusions, setExclusions] = useState('');
  const [technicalNotes, setTechnicalNotes] = useState('');

  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    void fetchCatalogTemplates()
      .then((list) => {
        setTemplates(list);
        if (list.length > 0) {
          setSelectedPresetIds([list[0].id]);
        }
      })
      .catch(() => undefined);

    void fetchStudioProfile()
      .then((profile) => {
        if (profile.defaultPaymentTerms) {
          setPaymentTerms((prev) => prev || profile.defaultPaymentTerms || '');
        }
        if (profile.defaultExclusions) {
          setExclusions((prev) => prev || profile.defaultExclusions || '');
        }
      })
      .catch(() => undefined);
  }, []);

  const togglePreset = (templateId: string) => {
    setSelectedPresetIds((prev) =>
      prev.includes(templateId) ? prev.filter((id) => id !== templateId) : [...prev, templateId],
    );
  };

  const handleNextStep = () => {
    setErrorMessage(null);
    if (step === 1) {
      if (!name.trim() || !location.trim()) {
        setErrorMessage('Complete el nombre y la ubicación de la obra.');
        return;
      }
      setStep(2);
      return;
    }

    if (step === 2) {
      if (structureMode === 'clone' && selectedPresetIds.length === 0) {
        setErrorMessage('Seleccione al menos una tipología constructiva para clonar.');
        return;
      }
      setStep(3);
    }
  };

  const handleCreate = async () => {
    setErrorMessage(null);
    if (!clientName.trim()) {
      setErrorMessage('El nombre del comitente es obligatorio.');
      return;
    }

    const term = Number(executionTermDays);
    const validity = Number(offerValidityDays);
    if (!Number.isFinite(term) || term <= 0 || !Number.isFinite(validity) || validity <= 0) {
      setErrorMessage('Plazo de obra y validez de oferta deben ser mayores a cero.');
      return;
    }

    setSaving(true);
    try {
      const created = await createProject({
        name: name.trim(),
        location: location.trim(),
        coveredAreaM2: Number(coveredArea || '0'),
        semiCoveredAreaM2: Number(semiCoveredArea || '0'),
        clientName: clientName.trim(),
        clientTaxId: clientTaxId.trim() || null,
        clientAddress: clientAddress.trim() || null,
        clientContact: clientContact.trim() || null,
        executionTermDays: term,
        offerValidityDays: validity,
        paymentTerms: paymentTerms.trim() || null,
        exclusions: exclusions.trim() || null,
        technicalNotes: technicalNotes.trim() || null,
        baseCurrencyCode: baseCurrency,
        secondaryCurrencyCode: secondaryCurrency,
        presetTemplateIds: structureMode === 'empty' ? [] : selectedPresetIds,
      });
      onCreated(created, { openInBudget: structureMode === 'empty' });
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al crear el proyecto.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <TechnicalModal
      title="Nuevo Proyecto de Arquitectura"
      code={`PASO ${step}/3`}
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          {step > 1 ? (
            <TechnicalButton
              variant="secondary"
              onClick={() => setStep((s) => (s === 3 ? 2 : 1))}
            >
              Anterior
            </TechnicalButton>
          ) : null}
          {step < 3 ? (
            <TechnicalButton variant="primary" onClick={handleNextStep}>
              Siguiente
            </TechnicalButton>
          ) : (
            <TechnicalButton
              variant="primary"
              disabled={saving}
              onClick={() => void handleCreate()}
            >
              {saving
                ? structureMode === 'empty'
                  ? 'Creando proyecto...'
                  : 'Clonando plantillas...'
                : 'Crear proyecto (v1)'}
            </TechnicalButton>
          )}
        </>
      }
    >
      <div className={styles.stepBar}>
        <span className={`${styles.stepItem} ${step === 1 ? styles.stepItemActive : ''}`}>
          1. Datos generales
        </span>
        <span className={`${styles.stepItem} ${step === 2 ? styles.stepItemActive : ''}`}>
          2. Estructura ({structureMode === 'empty' ? 'Vacía' : `${selectedPresetIds.length} preset`})
        </span>
        <span className={`${styles.stepItem} ${step === 3 ? styles.stepItemActive : ''}`}>
          3. Comitente y comercial
        </span>
      </div>

      <div className={styles.form}>
        {step === 1 ? (
          <>
            <FormField label="Nombre del proyecto" htmlFor="prj-name" required>
              <TechnicalInput
                id="prj-name"
                value={name}
                onChange={(e) => setName(e.target.value)}
                placeholder="Ej. Vivienda Unifamiliar Los Robles"
              />
            </FormField>

            <FormField label="Ubicación de la obra" htmlFor="prj-location" required>
              <TechnicalInput
                id="prj-location"
                value={location}
                onChange={(e) => setLocation(e.target.value)}
                placeholder="Ej. Tigre, Provincia de Buenos Aires"
              />
            </FormField>

            <div className={styles.rowTwo}>
              <FormField label="Superficie cubierta" htmlFor="prj-covered">
                <NumericInput
                  id="prj-covered"
                  value={coveredArea}
                  onChange={setCoveredArea}
                  maxDecimals={4}
                  unit="m²"
                />
              </FormField>
              <FormField label="Superficie semicubierta" htmlFor="prj-semicovered">
                <NumericInput
                  id="prj-semicovered"
                  value={semiCoveredArea}
                  onChange={setSemiCoveredArea}
                  maxDecimals={4}
                  unit="m²"
                />
              </FormField>
            </div>

            <div className={styles.rowTwo}>
              <FormField label="Moneda base" htmlFor="prj-base-curr">
                <TechnicalSelect
                  id="prj-base-curr"
                  value={baseCurrency}
                  onChange={(e) => setBaseCurrency(e.target.value)}
                >
                  <option value="ARS">ARS</option>
                  <option value="USD">USD</option>
                </TechnicalSelect>
              </FormField>
              <FormField label="Moneda secundaria" htmlFor="prj-sec-curr">
                <TechnicalSelect
                  id="prj-sec-curr"
                  value={secondaryCurrency}
                  onChange={(e) => setSecondaryCurrency(e.target.value)}
                >
                  <option value="USD">USD</option>
                  <option value="ARS">ARS</option>
                </TechnicalSelect>
              </FormField>
            </div>
          </>
        ) : null}

        {step === 2 ? (
          <>
            <SegmentedControl
              ariaLabel="Modo de estructura inicial del presupuesto"
              value={structureMode}
              onChange={(nextMode) => {
                setErrorMessage(null);
                setStructureMode(nextMode);
              }}
              options={[
                { value: 'empty', label: 'Estructura vacía (recomendado)' },
                { value: 'clone', label: 'Clonar plantilla completa' },
              ]}
            />

            {structureMode === 'empty' ? (
              <div className={styles.noticeBox}>
                <strong>Carga selectiva ágil:</strong> crea el proyecto v1 limpio y abre
                directamente <strong>PRESUPUESTO Y APU</strong> para elegir solo los rubros,
                subrubros e ítems necesarios con <em>&quot;Agregar desde catálogo&quot;</em>.
                Catálogos disponibles:{' '}
                <span className={styles.mono}>
                  {templates
                    .map((tpl) => `${tpl.code} (${tpl.chapterCount} rub · ${tpl.itemCount} ítems)`)
                    .join(' · ')}
                </span>
                .
              </div>
            ) : (
              <>
                <div className={styles.noticeBox}>
                  Seleccione una o más tipologías. El sistema clonará todos los rubros e ítems en
                  forma independiente con <strong>cantidades y precios en 0</strong> listos para
                  computar y cotizar, sin alterar la Biblioteca Maestra.
                </div>
                <div className={styles.presetList}>
                  {templates.map((preset) => {
                    const checked = selectedPresetIds.includes(preset.id);
                    return (
                      <div
                        key={preset.id}
                        className={`${styles.presetOption} ${checked ? styles.presetOptionChecked : ''}`}
                      >
                        <TechnicalCheckbox
                          checked={checked}
                          ariaLabel={`Clonar plantilla ${preset.code} ${preset.name}`}
                          onChange={() => togglePreset(preset.id)}
                        />
                        <div>
                          <div className={styles.presetMeta}>
                            {preset.code} · {preset.name} ({preset.chapterCount} rubros /{' '}
                            {preset.itemCount} ítems)
                          </div>
                          <div className={styles.presetDesc}>{preset.description}</div>
                        </div>
                      </div>
                    );
                  })}
                </div>
              </>
            )}
          </>
        ) : null}

        {step === 3 ? (
          <>
            <div className={styles.rowTwo}>
              <FormField label="Nombre del comitente" htmlFor="prj-client" required>
                <TechnicalInput
                  id="prj-client"
                  value={clientName}
                  onChange={(e) => setClientName(e.target.value)}
                  placeholder="Apellido y Nombre / Razón Social"
                />
              </FormField>
              <FormField label="CUIT / ID Fiscal" htmlFor="prj-client-tax">
                <TechnicalInput
                  id="prj-client-tax"
                  mono
                  value={clientTaxId}
                  onChange={(e) => setClientTaxId(e.target.value)}
                  placeholder="20-00000000-0"
                />
              </FormField>
            </div>

            <div className={styles.rowTwo}>
              <FormField label="Domicilio comitente" htmlFor="prj-client-addr">
                <TechnicalInput
                  id="prj-client-addr"
                  value={clientAddress}
                  onChange={(e) => setClientAddress(e.target.value)}
                />
              </FormField>
              <FormField label="Contacto comitente" htmlFor="prj-client-contact">
                <TechnicalInput
                  id="prj-client-contact"
                  value={clientContact}
                  onChange={(e) => setClientContact(e.target.value)}
                />
              </FormField>
            </div>

            <div className={styles.rowTwo}>
              <FormField label="Plazo de obra (días)" htmlFor="prj-term" required>
                <NumericInput
                  id="prj-term"
                  value={executionTermDays}
                  onChange={setExecutionTermDays}
                  maxDecimals={0}
                  unit="días"
                />
              </FormField>
              <FormField label="Validez de oferta (días)" htmlFor="prj-validity" required>
                <NumericInput
                  id="prj-validity"
                  value={offerValidityDays}
                  onChange={setOfferValidityDays}
                  maxDecimals={0}
                  unit="días"
                />
              </FormField>
            </div>

            <FormField label="Condiciones de pago" htmlFor="prj-payment">
              <TechnicalTextarea
                id="prj-payment"
                value={paymentTerms}
                onChange={(e) => setPaymentTerms(e.target.value)}
              />
            </FormField>

            <FormField label="Exclusiones" htmlFor="prj-exclusions">
              <TechnicalTextarea
                id="prj-exclusions"
                value={exclusions}
                onChange={(e) => setExclusions(e.target.value)}
              />
            </FormField>

            <FormField label="Aclaraciones técnicas" htmlFor="prj-notes">
              <TechnicalTextarea
                id="prj-notes"
                value={technicalNotes}
                onChange={(e) => setTechnicalNotes(e.target.value)}
              />
            </FormField>
          </>
        ) : null}

        {errorMessage ? (
          <div className={styles.errorBox} role="alert">
            {errorMessage}
          </div>
        ) : null}
      </div>
    </TechnicalModal>
  );
}
