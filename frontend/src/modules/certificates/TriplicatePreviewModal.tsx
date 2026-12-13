import { useEffect, useState } from 'react';
import { DataField } from '../../components/ui/DataField';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { ApiError } from '../../services/apiClient';
import { fetchTriplicatePayload } from '../../services/certificateService';
import type { CertificateTriplicatePayload } from '../../types/certificates';
import { formatMoney, formatNumber, formatPercent } from '../../utils/formatters';
import styles from './Certificates.module.css';

interface TriplicatePreviewModalProps {
  projectId: string;
  certificateId: string;
  onClose: () => void;
}

export function TriplicatePreviewModal({
  projectId,
  certificateId,
  onClose,
}: TriplicatePreviewModalProps) {
  const [payload, setPayload] = useState<CertificateTriplicatePayload | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    void fetchTriplicatePayload(projectId, certificateId)
      .then((res) => {
        if (active) {
          setPayload(res);
        }
      })
      .catch((err: unknown) => {
        if (active) {
          setError(
            err instanceof ApiError
              ? err.message
              : 'No se pudo generar la vista previa por triplicado.',
          );
        }
      });

    return () => {
      active = false;
    };
  }, [projectId, certificateId]);

  return (
    <TechnicalModal
      title="Vista Previa Oficial por Triplicado (ORIGINAL / DUPLICADO / TRIPLICADO)"
      code="CERT-3X"
      onClose={onClose}
      footer={
        <TechnicalButton variant="secondary" onClick={onClose}>
          Cerrar vista previa
        </TechnicalButton>
      }
    >
      {error ? (
        <div className={styles.errorBox} role="alert">
          {error}
        </div>
      ) : !payload ? (
        <p className={styles.meta}>Generando los 3 ejemplares oficiales...</p>
      ) : (
        <div className={styles.triplicateStack} aria-label="Ejemplares por triplicado">
          {payload.copies.map((copy) => (
            <section
              key={copy.copyLabel}
              className={styles.copySheet}
              aria-label={`Ejemplar ${copy.copyLabel}`}
            >
              <div className={styles.copyHeader}>
                <div>
                  <div className={styles.mono}>
                    <strong>{payload.studioName}</strong>
                    {payload.studioRegistration ? ` · Mat. ${payload.studioRegistration}` : ''}
                  </div>
                  <div className={styles.meta}>
                    Obra: {payload.projectCode} · {payload.projectName} ({payload.projectLocation})
                  </div>
                  <div className={styles.meta}>
                    Comitente: {payload.clientName}
                    {payload.clientTaxId ? ` · CUIT ${payload.clientTaxId}` : ''}
                  </div>
                </div>
                <div className={styles.group}>
                  <span className={styles.copyStamp}>{copy.copyLabel}</span>
                </div>
              </div>

              <div className={styles.meta}>
                {copy.recipientLabel} · <strong>{payload.certificate.certificateNumber}</strong> ·{' '}
                <span className={styles.noWrap}>
                  Período {payload.certificate.periodStart} a {payload.certificate.periodEnd}
                </span>{' '}
                · <span className={styles.noWrap}>Emisión {payload.certificate.issueDate}</span>
              </div>

              <div>
                {payload.certificate.lines.map((line) => (
                  <div key={`${copy.copyLabel}-${line.id}`} className={styles.lineRow}>
                    <span className={styles.mono}>
                      <strong>{line.itemCode}</strong> · {line.itemName} ({line.sourceVersionCode})
                    </span>
                    <span className={styles.mono}>
                      Ant.: {formatNumber(line.previousCertifiedQuantity)} · Período:{' '}
                      {formatNumber(line.currentPeriodQuantity)} · Acum.:{' '}
                      {formatNumber(line.accumulatedQuantity)}/{formatNumber(line.contractQuantity)}{' '}
                      {line.unit} ({formatPercent(line.accumulatedPercentage)}) ·{' '}
                      <strong>
                        {formatMoney(line.currentPeriodAmount, payload.certificate.baseCurrencyCode)}
                      </strong>
                    </span>
                  </div>
                ))}
              </div>

              <div className={styles.liquidationGrid}>
                <DataField
                  label="Directo Período"
                  value={formatMoney(
                    payload.certificate.directCurrentPeriodAmount,
                    payload.certificate.baseCurrencyCode,
                  )}
                  mono
                />
                <DataField
                  label="Indirectos + Hon."
                  value={formatMoney(
                    payload.certificate.proportionalIndirectsAmount +
                      payload.certificate.proportionalFeesAmount,
                    payload.certificate.baseCurrencyCode,
                  )}
                  mono
                />
                <DataField
                  label="Deducciones (Reparo/Ant.)"
                  value={formatMoney(
                    payload.certificate.retentionFundAmount +
                      payload.certificate.advanceDeductionAmount,
                    payload.certificate.baseCurrencyCode,
                  )}
                  mono
                />
                <DataField
                  label="NETO A PAGAR"
                  value={`${formatMoney(payload.certificate.netPayablePrimary, payload.certificate.baseCurrencyCode)} | ${formatMoney(payload.certificate.netPayableSecondary, payload.certificate.secondaryCurrencyCode)}`}
                  mono
                />
              </div>

              <div className={styles.signaturesGrid}>
                {copy.signatureBlocks.map((sig) => (
                  <div key={`${copy.copyLabel}-${sig.roleTitle}`} className={styles.signatureBox}>
                    <span className={styles.signatureLine}>{sig.roleTitle}</span>
                    <span className={styles.meta}>{sig.counterpartyName}</span>
                    <span className={styles.meta}>{sig.clarificationLine}</span>
                  </div>
                ))}
              </div>
            </section>
          ))}
        </div>
      )}
    </TechnicalModal>
  );
}
