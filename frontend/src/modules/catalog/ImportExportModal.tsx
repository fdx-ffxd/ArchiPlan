import { useState } from 'react';
import { FormField } from '../../components/ui/FormField';
import { SegmentedControl } from '../../components/ui/SegmentedControl';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalTextarea } from '../../components/ui/TechnicalTextarea';
import { ApiError } from '../../services/apiClient';
import {
  exportCatalogJson,
  exportCatalogSql,
  importCatalogJson,
  importCatalogSqlBatch,
} from '../../services/catalogService';
import type { CatalogImportResult } from '../../types/catalog';
import formStyles from './CatalogForm.module.css';
import styles from './ImportExportModal.module.css';

interface ImportExportModalProps {
  scope: 'global' | 'tenant';
  onClose: () => void;
  onApplied: (message: string) => void;
}

export function ImportExportModal({ scope, onClose, onApplied }: ImportExportModalProps) {
  const [format, setFormat] = useState<'json' | 'sql'>('json');
  const [payloadText, setPayloadText] = useState('');
  const [preview, setPreview] = useState<CatalogImportResult | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const handleLoadExport = async (targetFormat: 'json' | 'sql') => {
    setBusy(true);
    setErrorMessage(null);
    setPreview(null);
    try {
      setFormat(targetFormat);
      if (targetFormat === 'json') {
        const doc = await exportCatalogJson(scope);
        setPayloadText(JSON.stringify(doc, null, 2));
      } else {
        const sql = await exportCatalogSql(scope);
        setPayloadText(sql);
      }
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al exportar catálogo.');
    } finally {
      setBusy(false);
    }
  };

  const handleRunImport = async (dryRun: boolean) => {
    setBusy(true);
    setErrorMessage(null);
    try {
      let result: CatalogImportResult;
      if (format === 'json') {
        let parsed: unknown;
        try {
          parsed = JSON.parse(payloadText);
        } catch {
          setErrorMessage('El contenido JSON no tiene una sintaxis válida.');
          return;
        }
        result = await importCatalogJson({ dryRun, scope, document: parsed });
      } else {
        result = await importCatalogSqlBatch({ dryRun, scope, sqlScript: payloadText });
      }

      setPreview(result);
      if (!dryRun && result.applied) {
        onApplied(
          `Importación ${format.toUpperCase()} aplicada: +${result.createdCount} nuevos, ~${result.updatedCount} actualizados.`,
        );
      }
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al procesar importación.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <TechnicalModal
      title="Importación / Exportación Determinista (JSON y SQL)"
      code={scope.toUpperCase()}
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cerrar
          </TechnicalButton>
          <TechnicalButton
            variant="secondary"
            disabled={busy || !payloadText.trim()}
            onClick={() => void handleRunImport(true)}
          >
            Vista previa (Dry-Run)
          </TechnicalButton>
          <TechnicalButton
            variant="primary"
            disabled={busy || !payloadText.trim() || !preview}
            onClick={() => void handleRunImport(false)}
          >
            Confirmar y aplicar
          </TechnicalButton>
        </>
      }
    >
      <div className={styles.controlsHeader}>
        <SegmentedControl
          ariaLabel="Formato de importación"
          value={format}
          onChange={(next) => {
            setFormat(next);
            setPreview(null);
            setErrorMessage(null);
          }}
          options={[
            { value: 'json', label: 'JSON (schemaVersion 1.0)' },
            { value: 'sql', label: 'SQL Seguro (Lote Insumos)' },
          ]}
        />

        <div className={styles.exportRow}>
          <TechnicalButton
            variant="secondary"
            size="sm"
            disabled={busy}
            onClick={() => void handleLoadExport('json')}
          >
            Exportar JSON actual
          </TechnicalButton>
          <TechnicalButton
            variant="secondary"
            size="sm"
            disabled={busy}
            onClick={() => void handleLoadExport('sql')}
          >
            Exportar SQL actual
          </TechnicalButton>
        </div>
      </div>

      <FormField
        label={format === 'json' ? 'Documento JSON v1.0' : 'Script SQL parametrizado permitido'}
        htmlFor="import-payload"
        hint="Ejecute primero Vista previa (Dry-Run) para auditar los cambios antes de confirmar."
      >
        <TechnicalTextarea
          id="import-payload"
          mono
          rows={8}
          value={payloadText}
          onChange={(e) => {
            setPayloadText(e.target.value);
            setPreview(null);
          }}
          placeholder={
            format === 'json'
              ? '{ "schemaVersion": "1.0", "resources": [...], "templates": [] }'
              : "UPDATE catalog_resources SET unit_price = 12500.0000, effective_date = '2026-12-12' WHERE code = 'MAT-0001';"
          }
        />
      </FormField>

      {errorMessage ? (
        <div className={formStyles.errorBox} role="alert">
          {errorMessage}
        </div>
      ) : null}

      {preview ? (
        <div className={styles.diffPanel} aria-label="Vista previa de cambios">
          <div className={styles.diffSummary}>
            <span>ESQUEMA: v{preview.schemaVersion}</span>
            <span>NUEVOS: {preview.createdCount}</span>
            <span>ACTUALIZADOS: {preview.updatedCount}</span>
            <span>SIN CAMBIOS: {preview.unchangedCount}</span>
          </div>
          <div className={styles.diffList}>
            {preview.changes.map((change) => (
              <div key={`${change.entityType}-${change.code}`} className={styles.diffItem}>
                <div>
                  <span className={styles.diffCode}>{change.code}</span> · {change.fieldSummary}
                </div>
                <StatusBadge
                  label={change.action}
                  variant={
                    change.action === 'CREATE'
                      ? 'solid'
                      : change.action === 'UPDATE'
                        ? 'subtle'
                        : 'outline'
                  }
                />
              </div>
            ))}
          </div>
        </div>
      ) : null}
    </TechnicalModal>
  );
}
