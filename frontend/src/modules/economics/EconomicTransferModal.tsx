import { useState } from 'react';
import { DataField } from '../../components/ui/DataField';
import { FormField } from '../../components/ui/FormField';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { TechnicalTextarea } from '../../components/ui/TechnicalTextarea';
import { ApiError } from '../../services/apiClient';
import {
  exportEconomicsJson,
  exportEconomicsSql,
  importEconomicsJson,
  importEconomicsSql,
} from '../../services/economicsService';
import type { EconomicExportDocument, EconomicImportResult } from '../../types/economics';
import styles from './EconomicsForm.module.css';

interface EconomicTransferModalProps {
  canWriteGlobal: boolean;
  defaultScope: 'global' | 'tenant';
  onClose: () => void;
  onImported: (result: EconomicImportResult) => void;
}

export function EconomicTransferModal({
  canWriteGlobal,
  defaultScope,
  onClose,
  onImported,
}: EconomicTransferModalProps) {
  const [format, setFormat] = useState<'json' | 'sql'>('json');
  const [scope, setScope] = useState<'global' | 'tenant'>(defaultScope);
  const [payloadText, setPayloadText] = useState('');
  const [preview, setPreview] = useState<EconomicImportResult | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleExport = async () => {
    setBusy(true);
    setError(null);
    setPreview(null);
    try {
      if (format === 'json') {
        const doc = await exportEconomicsJson(canWriteGlobal ? scope : undefined);
        setPayloadText(JSON.stringify(doc, null, 2));
      } else {
        const sql = await exportEconomicsSql(canWriteGlobal ? scope : undefined);
        setPayloadText(sql);
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al exportar series económicas.');
    } finally {
      setBusy(false);
    }
  };

  const handleImport = async (dryRun: boolean) => {
    setBusy(true);
    setError(null);
    try {
      let result: EconomicImportResult;
      if (format === 'json') {
        let parsed: EconomicExportDocument;
        try {
          parsed = JSON.parse(payloadText) as EconomicExportDocument;
        } catch {
          setError('El contenido no es un JSON válido.');
          setBusy(false);
          return;
        }
        result = await importEconomicsJson({
          scope: canWriteGlobal ? scope : 'tenant',
          dryRun,
          document: parsed,
        });
      } else {
        result = await importEconomicsSql({
          scope: canWriteGlobal ? scope : 'tenant',
          dryRun,
          sqlScript: payloadText,
        });
      }

      if (dryRun) {
        setPreview(result);
      } else {
        onImported(result);
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al procesar la importación.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <TechnicalModal
      title="Importación / Exportación JSON y SQL (TC e Índices)"
      code="ECO-IO"
      onClose={onClose}
      footer={
        <>
          <TechnicalButton variant="secondary" onClick={onClose}>
            Cerrar
          </TechnicalButton>
          <TechnicalButton
            variant="secondary"
            disabled={busy || !payloadText.trim()}
            onClick={() => void handleImport(true)}
          >
            Previsualizar (Dry-Run)
          </TechnicalButton>
          <TechnicalButton
            variant="primary"
            disabled={busy || !preview}
            onClick={() => void handleImport(false)}
          >
            Aplicar importación
          </TechnicalButton>
        </>
      }
    >
      <div className={styles.sections}>
        {error ? (
          <div className={styles.error} role="alert">
            {error}
          </div>
        ) : null}

        <div className={styles.gridThree}>
          <FormField label="Formato" htmlFor="eco-io-format">
            <TechnicalSelect
              id="eco-io-format"
              value={format}
              onChange={(e) => {
                setFormat(e.target.value as 'json' | 'sql');
                setPreview(null);
              }}
            >
              <option value="json">JSON versionado (schemaVersion 1.0)</option>
              <option value="sql">Script SQL idempotente (PostgreSQL)</option>
            </TechnicalSelect>
          </FormField>

          {canWriteGlobal ? (
            <FormField label="Ámbito destino" htmlFor="eco-io-scope">
              <TechnicalSelect
                id="eco-io-scope"
                value={scope}
                onChange={(e) => setScope(e.target.value as 'global' | 'tenant')}
              >
                <option value="tenant">Estudio (Tenant)</option>
                <option value="global">Global (Sistema)</option>
              </TechnicalSelect>
            </FormField>
          ) : null}

          <FormField label="Respaldo actual">
            <TechnicalButton
              variant="secondary"
              size="md"
              fullWidth
              disabled={busy}
              onClick={() => void handleExport()}
            >
              Exportar {format.toUpperCase()} actual
            </TechnicalButton>
          </FormField>
        </div>

        <FormField label={`Contenido ${format.toUpperCase()}`} htmlFor="eco-io-text">
          <TechnicalTextarea
            id="eco-io-text"
            mono
            rows={8}
            value={payloadText}
            onChange={(e) => {
              setPayloadText(e.target.value);
              setPreview(null);
            }}
            placeholder={
              format === 'json'
                ? 'Pegue un documento JSON schemaVersion "1.0" o presione Exportar...'
                : 'Pegue sentencias INSERT INTO exchange_rates / price_index_records...'
            }
          />
        </FormField>

        {preview ? (
          <section className={styles.section}>
            <div className={styles.summaryStrip}>
              <DataField label="Altas nuevas" value={String(preview.createdCount)} mono />
              <DataField label="Actualizaciones" value={String(preview.updatedCount)} mono />
              <DataField label="Sin cambios" value={String(preview.unchangedCount)} mono />
            </div>
            <div className={styles.list}>
              {preview.changes.map((c, idx) => (
                <div key={`${c.entityKind}-${c.key}-${idx}`} className={styles.rowCard}>
                  <div className={styles.rowDetails}>
                    <div className={styles.mono}>
                      <strong>{c.key}</strong> · {c.oldValue !== null ? `${c.oldValue} → ` : ''}
                      {c.newValue}
                    </div>
                    <div className={styles.meta}>{c.detail}</div>
                  </div>
                  <StatusBadge label={c.action} variant="outline" />
                </div>
              ))}
            </div>
          </section>
        ) : null}
      </div>
    </TechnicalModal>
  );
}
