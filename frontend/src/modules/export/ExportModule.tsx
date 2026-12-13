import { useCallback, useEffect, useState } from 'react';
import { useNonceTrigger } from '../workspace/useNonceTrigger';
import { FormField } from '../../components/ui/FormField';
import { ProjectContextBar } from '../../components/ui/ProjectContextBar';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCard } from '../../components/ui/TechnicalCard';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { fetchCertificates } from '../../services/certificateService';
import {
  downloadClientBudgetPdf,
  downloadProfessionalBudgetPdf,
  downloadProfessionalExcel,
  downloadTriplicateCertificatePdf,
} from '../../services/exportService';
import { fetchProjectDetail, fetchProjects } from '../../services/projectService';
import type { WorkCertificate } from '../../types/certificates';
import type { ProjectDetail, ProjectSummary } from '../../types/projects';
import styles from './ExportModule.module.css';

interface ExportModuleProps {
  initialProjectId: string | null;
  initialVersionId: string | null;
  triggerPdfClientNonce: number;
  triggerPdfProfessionalNonce: number;
  triggerExcelNonce: number;
  onNotify: (code: string, message: string) => void;
}

type ExportKind = 'pdf-client' | 'pdf-professional' | 'excel' | 'pdf-triplicate';

export function ExportModule({
  initialProjectId,
  initialVersionId,
  triggerPdfClientNonce,
  triggerPdfProfessionalNonce,
  triggerExcelNonce,
  onNotify,
}: ExportModuleProps) {
  const [projects, setProjects] = useState<ProjectSummary[]>([]);
  const [selectedProjectId, setSelectedProjectId] = useState<string>(initialProjectId ?? '');
  const [projectDetail, setProjectDetail] = useState<ProjectDetail | null>(null);
  const [selectedVersionId, setSelectedVersionId] = useState<string>(initialVersionId ?? '');
  const [certificates, setCertificates] = useState<WorkCertificate[]>([]);
  const [selectedCertificateId, setSelectedCertificateId] = useState<string>('');
  const [excelIndexType, setExcelIndexType] = useState<'NONE' | 'IPC' | 'ICC'>('NONE');

  const [busyKind, setBusyKind] = useState<ExportKind | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    fetchProjects()
      .then((list) => {
        if (!active) return;
        setProjects(list);
        setSelectedProjectId((prev) => {
          if (prev && list.some((p) => p.id === prev)) return prev;
          if (initialProjectId && list.some((p) => p.id === initialProjectId)) return initialProjectId;
          return list[0]?.id ?? '';
        });
      })
      .catch((err: unknown) => {
        if (active) {
          setError(err instanceof Error ? err.message : 'No se pudieron cargar los proyectos.');
        }
      });
    return () => {
      active = false;
    };
  }, [initialProjectId]);

  useEffect(() => {
    if (!selectedProjectId) {
      setProjectDetail(null);
      setSelectedVersionId('');
      setCertificates([]);
      setSelectedCertificateId('');
      return;
    }

    let active = true;
    Promise.all([fetchProjectDetail(selectedProjectId), fetchCertificates(selectedProjectId)])
      .then(([detail, certs]) => {
        if (!active) return;
        setProjectDetail(detail);
        setSelectedVersionId((prev) => {
          if (prev && detail.versions.some((v) => v.id === prev)) return prev;
          if (initialVersionId && detail.versions.some((v) => v.id === initialVersionId)) {
            return initialVersionId;
          }
          return detail.selectedVersion?.id ?? detail.versions[0]?.id ?? '';
        });
        setCertificates(certs);
        setSelectedCertificateId((prev) => {
          if (prev && certs.some((c) => c.id === prev)) return prev;
          return certs[0]?.id ?? '';
        });
      })
      .catch((err: unknown) => {
        if (active) {
          setError(err instanceof Error ? err.message : 'No se pudo cargar el detalle del proyecto.');
        }
      });

    return () => {
      active = false;
    };
  }, [selectedProjectId, initialVersionId]);

  const handleDownload = useCallback(
    async (kind: ExportKind) => {
      if (!selectedProjectId) return;
      if (kind !== 'pdf-triplicate' && !selectedVersionId) return;
      if (kind === 'pdf-triplicate' && !selectedCertificateId) return;

      setBusyKind(kind);
      setError(null);
      try {
        let fileName: string;
        if (kind === 'pdf-client') {
          fileName = await downloadClientBudgetPdf(selectedProjectId, selectedVersionId);
          onNotify('PDF-CLI', `Descargado: ${fileName}`);
        } else if (kind === 'pdf-professional') {
          fileName = await downloadProfessionalBudgetPdf(selectedProjectId, selectedVersionId);
          onNotify('PDF-PRO', `Descargado: ${fileName}`);
        } else if (kind === 'excel') {
          fileName =
            excelIndexType === 'NONE'
              ? await downloadProfessionalExcel(selectedProjectId, selectedVersionId)
              : await downloadProfessionalExcel(selectedProjectId, selectedVersionId, {
                  indexType: excelIndexType,
                });
          onNotify('XLSX-PRO', `Descargado: ${fileName}`);
        } else {
          fileName = await downloadTriplicateCertificatePdf(
            selectedProjectId,
            selectedCertificateId,
          );
          onNotify('PDF-CERT', `Descargado: ${fileName}`);
        }
      } catch (err: unknown) {
        setError(err instanceof Error ? err.message : 'Error al generar el documento.');
      } finally {
        setBusyKind(null);
      }
    },
    [selectedProjectId, selectedVersionId, selectedCertificateId, excelIndexType, onNotify],
  );

  const readyForProjectExport = Boolean(selectedProjectId && selectedVersionId);

  useNonceTrigger(triggerPdfClientNonce, readyForProjectExport, () => {
    void handleDownload('pdf-client');
  });

  useNonceTrigger(triggerPdfProfessionalNonce, readyForProjectExport, () => {
    void handleDownload('pdf-professional');
  });

  useNonceTrigger(triggerExcelNonce, readyForProjectExport, () => {
    void handleDownload('excel');
  });

  const selectedVersion = projectDetail?.versions.find((v) => v.id === selectedVersionId);

  return (
    <div className={styles.container}>
      <ProjectContextBar
        ariaLabel="Contexto de exportación documental"
        left={
          <>
            <FormField label="Proyecto" htmlFor="export-project-select" className={styles.selectorItem}>
              <TechnicalSelect
                id="export-project-select"
                value={selectedProjectId}
                onChange={(e) => {
                  setSelectedProjectId(e.target.value);
                  setSelectedVersionId('');
                  setSelectedCertificateId('');
                }}
              >
                {projects.length === 0 ? (
                  <option value="">Sin proyectos disponibles</option>
                ) : (
                  projects.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.code} — {p.name}
                    </option>
                  ))
                )}
              </TechnicalSelect>
            </FormField>

            <FormField
              label="Versión de presupuesto"
              htmlFor="export-version-select"
              className={styles.selectorItem}
            >
              <TechnicalSelect
                id="export-version-select"
                value={selectedVersionId}
                onChange={(e) => setSelectedVersionId(e.target.value)}
                disabled={!projectDetail}
              >
                {projectDetail?.versions.map((v) => (
                  <option key={v.id} value={v.id}>
                    {v.versionCode} ({v.status})
                  </option>
                ))}
              </TechnicalSelect>
            </FormField>

            {selectedVersion ? (
              <div className={styles.badgeAnchor}>
                <StatusBadge
                  label={selectedVersion.status}
                  variant={selectedVersion.status === 'BORRADOR' ? 'outline' : 'solid'}
                />
              </div>
            ) : null}
          </>
        }
        right={
          selectedVersion ? (
            <span className={styles.metaSummary}>
              {selectedVersion.versionCode} · {selectedVersion.baseCurrencyCode} /{' '}
              {selectedVersion.secondaryCurrencyCode}
            </span>
          ) : undefined
        }
      />

      {error ? (
        <div className={styles.errorBox} role="alert">
          {error}
        </div>
      ) : null}

      <div className={styles.cardsGrid}>
        <TechnicalCard
          code="EXP-01"
          title="PDF para el Cliente (Oferta Comercial)"
          headerLayout="stacked"
          headerRight={<StatusBadge label="BLINDADO · PDF" variant="solid" />}
          actions={
            <TechnicalButton
              variant="primary"
              disabled={!selectedProjectId || !selectedVersionId || busyKind !== null}
              onClick={() => void handleDownload('pdf-client')}
            >
              {busyKind === 'pdf-client' ? 'Generando PDF Cliente...' : 'Descargar PDF Cliente'}
            </TechnicalButton>
          }
        >
          <p className={styles.description}>
            Documento comercial en escala de grises y vértices a 90° listo para entrega al comitente.
          </p>
          <ul className={styles.specList}>
            <li>Membrete con logotipo del estudio, datos del comitente, plazo y condiciones.</li>
            <li>Rubros, Subrubros e Ítems con unidad, cantidad, precio unitario y subtotal.</li>
            <li>Costos indirectos consolidados en un único ítem global (sin APUs ni desglose interno).</li>
          </ul>
        </TechnicalCard>

        <TechnicalCard
          code="EXP-02"
          title="PDF Legajo Técnico Profesional"
          headerLayout="stacked"
          headerRight={<StatusBadge label="COMPLETO · PDF" variant="outline" />}
          actions={
            <TechnicalButton
              variant="primary"
              disabled={!selectedProjectId || !selectedVersionId || busyKind !== null}
              onClick={() => void handleDownload('pdf-professional')}
            >
              {busyKind === 'pdf-professional'
                ? 'Generando PDF Profesional...'
                : 'Descargar PDF Profesional'}
            </TechnicalButton>
          }
        >
          <p className={styles.description}>
            Legajo interno del arquitecto con todos los anexos de cálculo y auditoría técnica.
          </p>
          <ul className={styles.specList}>
            <li>Presupuesto discriminado (Materiales, Mano de Obra e Incidencia %).</li>
            <li>Anexo completo de APUs por ítem con rendimientos y desperdicios teóricos.</li>
            <li>Anexos de Indirectos/Honorarios, Explosión ABC, Control Real y Curva S.</li>
          </ul>
        </TechnicalCard>

        <TechnicalCard
          code="EXP-03"
          title="Planilla Excel Profesional (.xlsx)"
          headerLayout="stacked"
          headerRight={<StatusBadge label="FÓRMULAS VIVAS · 6 HOJAS" variant="solid" />}
          actions={
            <TechnicalButton
              variant="primary"
              disabled={!selectedProjectId || !selectedVersionId || busyKind !== null}
              onClick={() => void handleDownload('excel')}
            >
              {busyKind === 'excel' ? 'Generando Excel (.xlsx)...' : 'Descargar Excel (.xlsx)'}
            </TechnicalButton>
          }
        >
          <p className={styles.description}>
            Libro de cálculo auditable con 6 hojas interconectadas mediante fórmulas reales de Excel.
          </p>
          <ul className={styles.specList}>
            <li>01_Resumen ↔ 02_Presupuesto ↔ 03_APU con fórmulas =SUM y =ROUND vivas.</li>
            <li>04_Explosion_Insumos y 05_Indirectos_Honorarios con parámetros editables.</li>
            <li>06_Control_y_Curva con desvíos reales y acumulados mensuales de Curva S.</li>
          </ul>

          <div className={styles.certSelectorBox}>
            <FormField label="Índice para Curva S (06_Control_y_Curva)" htmlFor="export-excel-index-select">
              <TechnicalSelect
                id="export-excel-index-select"
                value={excelIndexType}
                onChange={(e) => setExcelIndexType(e.target.value as 'NONE' | 'IPC' | 'ICC')}
              >
                <option value="NONE">Sin ajuste por índice (Nominal)</option>
                <option value="IPC">Ajustado por IPC</option>
                <option value="ICC">Ajustado por ICC</option>
              </TechnicalSelect>
            </FormField>
          </div>
        </TechnicalCard>

        <TechnicalCard
          code="EXP-04"
          title="PDF Certificado de Obra por Triplicado"
          headerLayout="stacked"
          headerRight={<StatusBadge label="3 JUEGOS · PDF" variant="outline" />}
          actions={
            <TechnicalButton
              variant="primary"
              disabled={!selectedProjectId || !selectedCertificateId || busyKind !== null}
              onClick={() => void handleDownload('pdf-triplicate')}
            >
              {busyKind === 'pdf-triplicate'
                ? 'Generando PDF Triplicado...'
                : 'Descargar Certificado Triplicado'}
            </TechnicalButton>
          }
        >
          <p className={styles.description}>
            Emisión oficial consecutiva en un único PDF con saltos de página: ORIGINAL, DUPLICADO y TRIPLICADO.
          </p>

          <div className={styles.certSelectorBox}>
            <FormField label="Certificado de obra" htmlFor="export-certificate-select">
              <TechnicalSelect
                id="export-certificate-select"
                value={selectedCertificateId}
                onChange={(e) => setSelectedCertificateId(e.target.value)}
                disabled={certificates.length === 0}
              >
                {certificates.length === 0 ? (
                  <option value="">Sin certificados creados en este proyecto</option>
                ) : (
                  certificates.map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.certificateNumber} ({c.status}) · {c.periodStart} a {c.periodEnd}
                    </option>
                  ))
                )}
              </TechnicalSelect>
            </FormField>
          </div>

          <p className={styles.helperText}>
            Incluye ítems certificados, redeterminación IPC/ICC, retenciones y 3 bloques de firma.
          </p>
        </TechnicalCard>
      </div>
    </div>
  );
}
