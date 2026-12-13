import { useEffect, useState } from 'react';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCheckbox } from '../../components/ui/TechnicalCheckbox';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { ApiError } from '../../services/apiClient';
import { fetchCatalogTemplates } from '../../services/catalogService';
import {
  createAdditionalBudgetVersion,
  freezeBudgetVersion,
  issueBudgetVersion,
  syncCatalogPrices,
} from '../../services/projectService';
import type { CatalogTemplateSummary } from '../../types/catalog';
import type {
  BudgetVersionDetail,
  CatalogPriceSyncResult,
} from '../../types/projects';
import { formatMoney } from '../../utils/formatters';
import styles from './ProjectForm.module.css';

export function SyncPricesModal({
  projectId,
  version,
  onClose,
  onApplied,
}: {
  projectId: string;
  version: BudgetVersionDetail;
  onClose: () => void;
  onApplied: (message: string) => void;
}) {
  const [preview, setPreview] = useState<CatalogPriceSyncResult | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    setBusy(true);
    void syncCatalogPrices(projectId, version.id, true)
      .then((res) => setPreview(res))
      .catch((error) =>
        setErrorMessage(
          error instanceof ApiError ? error.message : 'Error al calcular vista previa.',
        ),
      )
      .finally(() => setBusy(false));
  }, [projectId, version.id]);

  const handleApply = async () => {
    setBusy(true);
    setErrorMessage(null);
    try {
      const result = await syncCatalogPrices(projectId, version.id, false);
      onApplied(`Precios sincronizados en ${version.versionCode}: ${result.updatedCount} cambios.`);
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al sincronizar precios.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <TechnicalModal
      title={`Sincronizar Precios desde Catálogo (${version.versionCode})`}
      code="SYNC"
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cerrar
          </TechnicalButton>
          <TechnicalButton
            variant="primary"
            disabled={busy || !preview || preview.updatedCount === 0}
            onClick={() => void handleApply()}
          >
            {busy ? 'Procesando...' : 'Aplicar actualización'}
          </TechnicalButton>
        </>
      }
    >
      <div className={styles.form}>
        <div className={styles.noticeBox}>
          Vista previa determinista de insumos en <strong>{version.versionCode}</strong> cuyos
          precios difieren de la Biblioteca Maestra. Esta operación solo está habilitada en estado{' '}
          <strong>BORRADOR</strong>.
        </div>

        {errorMessage ? (
          <div className={styles.errorBox} role="alert">
            {errorMessage}
          </div>
        ) : null}

        {preview ? (
          preview.changes.length === 0 ? (
            <div className={styles.noticeBox}>
              Todos los insumos ({preview.unchangedCount}) ya coinciden con la Biblioteca Maestra.
            </div>
          ) : (
            <div className={styles.diffList} aria-label="Cambios de precios detectados">
              {preview.changes.map((ch) => (
                <div key={`${ch.itemCode}-${ch.resourceCode}`} className={styles.diffItem}>
                  <div>
                    <span className={styles.mono}>
                      {ch.itemCode} · {ch.resourceCode}
                    </span>{' '}
                    — {ch.resourceName}
                  </div>
                  <span className={styles.mono}>
                    {formatMoney(ch.oldUnitPrice, ch.oldCurrencyCode)} →{' '}
                    {formatMoney(ch.newUnitPrice, ch.newCurrencyCode)}
                  </span>
                </div>
              ))}
            </div>
          )
        ) : null}
      </div>
    </TechnicalModal>
  );
}

export function FreezeIssueModal({
  projectId,
  version,
  onClose,
  onCompleted,
}: {
  projectId: string;
  version: BudgetVersionDetail;
  onClose: () => void;
  onCompleted: (updated: BudgetVersionDetail, message: string) => void;
}) {
  const [busy, setBusy] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const handleAction = async (mode: 'issue' | 'freeze') => {
    setBusy(true);
    setErrorMessage(null);
    try {
      const updated =
        mode === 'issue'
          ? await issueBudgetVersion(projectId, version.id)
          : await freezeBudgetVersion(projectId, version.id);
      onCompleted(
        updated,
        mode === 'issue'
          ? `Versión ${updated.versionCode} emitida con hash SHA-256.`
          : `Versión ${updated.versionCode} congelada de forma inmutable.`,
      );
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al cambiar estado.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <TechnicalModal
      title={`Emitir / Congelar Versión ${version.versionCode}`}
      code={version.status}
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          {version.status === 'BORRADOR' ? (
            <TechnicalButton
              variant="secondary"
              disabled={busy}
              onClick={() => void handleAction('issue')}
            >
              Emitir (EMITIDO)
            </TechnicalButton>
          ) : null}
          <TechnicalButton
            variant="primary"
            disabled={busy || version.status === 'CONGELADO'}
            onClick={() => void handleAction('freeze')}
          >
            Congelar definitivamente
          </TechnicalButton>
        </>
      }
    >
      <div className={styles.form}>
        <div className={styles.noticeBox}>
          Una vez emitida o congelada, la versión <strong>{version.versionCode}</strong> quedará
          sellada con hash SHA-256 determinista y cualquier intento de edición será bloqueado
          (HTTP 409). Para cambios posteriores deberá crear una nueva versión (vN+1) o un Adicional.
        </div>
        {errorMessage ? (
          <div className={styles.errorBox} role="alert">
            {errorMessage}
          </div>
        ) : null}
      </div>
    </TechnicalModal>
  );
}

export function CreateAdditionalModal({
  projectId,
  baseVersionId,
  baseVersionCode,
  onClose,
  onCreated,
}: {
  projectId: string;
  baseVersionId: string;
  baseVersionCode: string;
  onClose: () => void;
  onCreated: (created: BudgetVersionDetail) => void;
}) {
  const [templates, setTemplates] = useState<CatalogTemplateSummary[]>([]);
  const [selectedPresetIds, setSelectedPresetIds] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  useEffect(() => {
    void fetchCatalogTemplates()
      .then(setTemplates)
      .catch(() => undefined);
  }, []);

  const togglePreset = (id: string) => {
    setSelectedPresetIds((prev) =>
      prev.includes(id) ? prev.filter((item) => item !== id) : [...prev, id],
    );
  };

  const handleCreate = async () => {
    setBusy(true);
    setErrorMessage(null);
    try {
      const created = await createAdditionalBudgetVersion(projectId, {
        baseVersionId,
        presetTemplateIds: selectedPresetIds,
      });
      onCreated(created);
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al crear adicional.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <TechnicalModal
      title={`Nuevo Adicional de Obra (Base: ${baseVersionCode})`}
      code="ADIC"
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cancelar
          </TechnicalButton>
          <TechnicalButton
            variant="primary"
            disabled={busy}
            onClick={() => void handleCreate()}
          >
            {busy ? 'Creando...' : 'Crear Adicional'}
          </TechnicalButton>
        </>
      }
    >
      <div className={styles.form}>
        <div className={styles.noticeBox}>
          El adicional se vinculará a <strong>{baseVersionCode}</strong> sin alterar la línea base.
          Opcionalmente seleccione presets para pre-cargar rubros.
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
                  ariaLabel={`Pre-cargar preset ${preset.code} ${preset.name}`}
                  onChange={() => togglePreset(preset.id)}
                />
                <span className={styles.presetMeta}>
                  {preset.code} · {preset.name}
                </span>
              </div>
            );
          })}
        </div>
        {errorMessage ? (
          <div className={styles.errorBox} role="alert">
            {errorMessage}
          </div>
        ) : null}
      </div>
    </TechnicalModal>
  );
}
