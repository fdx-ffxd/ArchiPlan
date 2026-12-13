import { useCallback, useEffect, useState } from 'react';
import { useNonceTrigger } from '../workspace/useNonceTrigger';
import { DataField } from '../../components/ui/DataField';
import { FormField } from '../../components/ui/FormField';
import { ProjectContextBar } from '../../components/ui/ProjectContextBar';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCard } from '../../components/ui/TechnicalCard';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import {
  fetchCertificates,
  issueCertificate,
  voidCertificate,
} from '../../services/certificateService';
import { fetchProjectDetail, fetchProjects } from '../../services/projectService';
import type { WorkCertificate } from '../../types/certificates';
import type { BudgetVersionSummary, ProjectSummary } from '../../types/projects';
import { formatMoney, formatPercent } from '../../utils/formatters';
import styles from './Certificates.module.css';
import { CertificateWizardModal } from './CertificateWizardModal';
import { TriplicatePreviewModal } from './TriplicatePreviewModal';

interface CertificatesModuleProps {
  initialProjectId?: string | null;
  openNewCertificateNonce: number;
  onNotify: (code: string, message: string) => void;
}

export function CertificatesModule({
  initialProjectId = null,
  openNewCertificateNonce,
  onNotify,
}: CertificatesModuleProps) {
  const [projects, setProjects] = useState<ProjectSummary[]>([]);
  const [selectedProjectId, setSelectedProjectId] = useState<string>(initialProjectId ?? '');
  const [certifiableVersions, setCertifiableVersions] = useState<BudgetVersionSummary[]>([]);
  const [certificates, setCertificates] = useState<WorkCertificate[]>([]);
  const [wizardOpen, setWizardOpen] = useState(false);
  const [previewCertId, setPreviewCertId] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const loadProjects = useCallback(async () => {
    try {
      const list = await fetchProjects();
      setProjects(list);
      setSelectedProjectId((prev) => {
        if (prev && list.some((p) => p.id === prev)) {
          return prev;
        }
        return list[0]?.id ?? '';
      });
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al cargar proyectos.');
    }
  }, []);

  const loadProjectCertificates = useCallback(async (projectId: string) => {
    if (!projectId) {
      setCertifiableVersions([]);
      setCertificates([]);
      return;
    }

    setError(null);
    try {
      const [detail, certs] = await Promise.all([
        fetchProjectDetail(projectId),
        fetchCertificates(projectId),
      ]);
      setCertifiableVersions(
        detail.versions.filter(
          (v) => v.type === 'BASE' && (v.status === 'EMITIDO' || v.status === 'CONGELADO'),
        ),
      );
      setCertificates(certs);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al cargar certificados de obra.');
    }
  }, []);

  useEffect(() => {
    void loadProjects();
  }, [loadProjects]);

  useEffect(() => {
    if (selectedProjectId) {
      void loadProjectCertificates(selectedProjectId);
    }
  }, [selectedProjectId, loadProjectCertificates]);

  useNonceTrigger(openNewCertificateNonce, Boolean(selectedProjectId), () =>
    setWizardOpen(true),
  );

  const handleIssue = async (cert: WorkCertificate) => {
    setBusy(true);
    setError(null);
    try {
      const issued = await issueCertificate(cert.projectId, cert.id);
      await loadProjectCertificates(cert.projectId);
      onNotify('CERT-EM', `Certificado ${issued.certificateNumber} emitido de forma inmutable.`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo emitir el certificado.');
    } finally {
      setBusy(false);
    }
  };

  const handleVoid = async (cert: WorkCertificate) => {
    setBusy(true);
    setError(null);
    try {
      const voided = await voidCertificate(cert.projectId, cert.id, 'Anulado desde módulo Certificados');
      await loadProjectCertificates(cert.projectId);
      onNotify('CERT-ANU', `Certificado ${voided.certificateNumber} anulado.`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No se pudo anular el certificado.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className={styles.container}>
      {error ? (
        <div className={styles.errorBox} role="alert">
          {error}
        </div>
      ) : null}

      <ProjectContextBar
        ariaLabel="Contexto de certificados de obra"
        left={
          <FormField label="Proyecto" htmlFor="certs-project" className={styles.projectWrap}>
            <TechnicalSelect
              id="certs-project"
              value={selectedProjectId}
              onChange={(e) => setSelectedProjectId(e.target.value)}
            >
              {projects.length === 0 ? (
                <option value="">Sin proyectos</option>
              ) : (
                projects.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.code} — {p.name}
                  </option>
                ))
              )}
            </TechnicalSelect>
          </FormField>
        }
        right={
          <StatusBadge
            label={`${certificates.length} CERTIFICADO(S) · ${certifiableVersions.length} VERSIÓN(ES) BASE`}
            variant="outline"
          />
        }
      />

      {certificates.length === 0 ? (
        <div className={styles.emptyState}>
          <p className={styles.emptyText}>
            Sin certificados registrados para este proyecto. Emita o congele una versión del
            presupuesto y cree el primer certificado (CERT-001).
          </p>
          <TechnicalButton
            variant="primary"
            size="md"
            disabled={!selectedProjectId}
            onClick={() => setWizardOpen(true)}
          >
            + Nuevo Certificado de Obra
          </TechnicalButton>
        </div>
      ) : (
        <div className={styles.cardGrid}>
          {certificates.map((cert) => (
            <TechnicalCard
              key={cert.id}
              code={cert.certificateNumber}
              title={`Período ${cert.periodStart} a ${cert.periodEnd}`}
              headerRight={
                <StatusBadge
                  label={cert.status}
                  variant={
                    cert.status === 'EMITIDO'
                      ? 'solid'
                      : cert.status === 'ANULADO'
                        ? 'dashed'
                        : 'outline'
                  }
                />
              }
              actions={
                <div className={styles.group}>
                  <TechnicalButton
                    variant="secondary"
                    size="sm"
                    onClick={() => setPreviewCertId(cert.id)}
                  >
                    Vista Previa Triplicado
                  </TechnicalButton>
                  {cert.status === 'BORRADOR' ? (
                    <TechnicalButton
                      variant="primary"
                      size="sm"
                      disabled={busy}
                      onClick={() => void handleIssue(cert)}
                    >
                      Emitir
                    </TechnicalButton>
                  ) : null}
                  {cert.status !== 'ANULADO' ? (
                    <TechnicalButton
                      variant="danger"
                      size="sm"
                      disabled={busy}
                      onClick={() => void handleVoid(cert)}
                    >
                      Anular
                    </TechnicalButton>
                  ) : null}
                </div>
              }
            >
              <div className={styles.metricsRow}>
                <DataField
                  label="Avance Acumulado"
                  value={`${formatPercent(cert.overallAccumulatedPercent)} (+${formatPercent(cert.overallCurrentPercent)})`}
                  mono
                />
                <DataField
                  label="Neto del Período"
                  value={formatMoney(cert.netPayablePrimary, cert.baseCurrencyCode)}
                  mono
                />
                <DataField
                  label="Equivalente"
                  value={formatMoney(cert.netPayableSecondary, cert.secondaryCurrencyCode)}
                  mono
                />
                <DataField label="Ítems certificados" value={String(cert.lines.length)} mono />
              </div>
            </TechnicalCard>
          ))}
        </div>
      )}

      {wizardOpen && selectedProjectId ? (
        <CertificateWizardModal
          projectId={selectedProjectId}
          certifiableVersions={certifiableVersions}
          onClose={() => setWizardOpen(false)}
          onCompleted={(cert, issued) => {
            setWizardOpen(false);
            void loadProjectCertificates(selectedProjectId);
            onNotify(
              issued ? 'CERT-EM' : 'CERT-BOR',
              issued
                ? `Certificado ${cert.certificateNumber} emitido oficialmente.`
                : `Borrador ${cert.certificateNumber} guardado.`,
            );
          }}
        />
      ) : null}

      {previewCertId && selectedProjectId ? (
        <TriplicatePreviewModal
          projectId={selectedProjectId}
          certificateId={previewCertId}
          onClose={() => setPreviewCertId(null)}
        />
      ) : null}
    </div>
  );
}
