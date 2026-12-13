import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { CertificatesModule } from './CertificatesModule';

describe('Fase 11: Certificados de Obra y Emisión por Triplicado', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('ejecuta el flujo de 3 pasos para crear/emitir un certificado y abre la vista previa por triplicado', async () => {
    const onNotify = vi.fn();

    const draftCert = {
      id: 'cert-1',
      projectId: 'prj-1',
      budgetVersionId: 'ver-1',
      sequenceNumber: 1,
      certificateNumber: 'CERT-001',
      periodStart: '2026-12-01',
      periodEnd: '2026-12-31',
      issueDate: '2027-01-02',
      status: 'BORRADOR',
      baseCurrencyCode: 'ARS',
      secondaryCurrencyCode: 'USD',
      appliedExchangeRateValue: 1200,
      appliedExchangeRateDate: '2026-12-01',
      appliedExchangeRateType: 'MEP',
      indexType: null,
      baseIndexPeriodCode: null,
      certIndexPeriodCode: null,
      indexAdjustmentFactor: 1,
      retentionFundPercent: 5,
      advanceDeductionPercent: 0,
      applyProportionalIndirects: true,
      applyProportionalFees: true,
      notes: null,
      directCurrentPeriodAmount: 400000,
      directAccumulatedAmount: 400000,
      proportionalIndirectsAmount: 0,
      proportionalFeesAmount: 0,
      subtotalBeforeAdjustment: 400000,
      indexAdjustmentAmount: 0,
      grossCurrentPeriodAmount: 400000,
      retentionFundAmount: 20000,
      advanceDeductionAmount: 0,
      netPayablePrimary: 380000,
      netPayableSecondary: 316.6667,
      overallPreviousPercent: 0,
      overallCurrentPercent: 40,
      overallAccumulatedPercent: 40,
      frozenHashSha256: null,
      issuedAtUtc: null,
      voidedAtUtc: null,
      voidReason: null,
      createdAtUtc: '2027-01-02T10:00:00Z',
      lines: [
        {
          id: 'line-1',
          projectItemId: 'itm-1',
          itemCode: 'R01.01.001',
          itemName: 'Losa H°A°',
          unit: 'm2',
          sourceVersionCode: 'v1',
          contractQuantity: 100,
          unitPriceSnapshot: 10000,
          previousCertifiedQuantity: 0,
          currentPeriodQuantity: 40,
          accumulatedQuantity: 40,
          previousPercentage: 0,
          currentPercentage: 40,
          accumulatedPercentage: 40,
          currentPeriodAmount: 400000,
          accumulatedAmount: 400000,
        },
      ],
    };

    const issuedCert = { ...draftCert, status: 'EMITIDO', frozenHashSha256: 'ABCD1234' };
    let storedCerts: unknown[] = [];

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString();

      if (url === '/api/projects') {
        return {
          ok: true,
          status: 200,
          json: async () => [
            {
              id: 'prj-1',
              code: 'PRY-2026-001',
              name: 'Edificio Certificación',
              location: 'Belgrano',
              coveredAreaM2: 300,
              semiCoveredAreaM2: 40,
              clientName: 'Comitente Cert',
              activeVersionId: 'ver-1',
              activeVersionCode: 'v1',
              activeVersionType: 'BASE',
              activeVersionStatus: 'CONGELADO',
              baseCurrencyCode: 'ARS',
              secondaryCurrencyCode: 'USD',
              directTotal: 1000000,
              versionCount: 1,
              createdAtUtc: '2026-12-01T00:00:00Z',
            },
          ],
        } as Response;
      }

      if (url.startsWith('/api/projects/prj-1') && !url.includes('/certificates') && !url.includes('/versions/')) {
        return {
          ok: true,
          status: 200,
          json: async () => ({
            id: 'prj-1',
            versions: [
              {
                id: 'ver-1',
                versionNumber: 1,
                versionCode: 'v1',
                type: 'BASE',
                status: 'CONGELADO',
                baseVersionId: null,
                issuedAtUtc: '2026-12-01T00:00:00Z',
                baseCurrencyCode: 'ARS',
                secondaryCurrencyCode: 'USD',
                frozenHashSha256: 'HASH',
                directTotal: 1000000,
                createdAtUtc: '2026-12-01T00:00:00Z',
              },
            ],
            selectedVersion: { id: 'ver-1' },
          }),
        } as Response;
      }

      if (url === '/api/projects/prj-1/certificates' && (!init?.method || init.method === 'GET')) {
        return { ok: true, status: 200, json: async () => storedCerts } as Response;
      }

      if (url === '/api/economics/exchange-rates' || url === '/api/economics/indices') {
        return { ok: true, status: 200, json: async () => [] } as Response;
      }

      if (url === '/api/projects/prj-1/versions/ver-1/certifiable-items') {
        return {
          ok: true,
          status: 200,
          json: async () => [
            {
              projectItemId: 'itm-1',
              itemCode: 'R01.01.001',
              itemName: 'Losa H°A°',
              unit: 'm2',
              sourceVersionCode: 'v1',
              contractQuantity: 100,
              unitPriceSnapshot: 10000,
              previousCertifiedQuantity: 0,
              remainingQuantity: 100,
            },
          ],
        } as Response;
      }

      if (url === '/api/projects/prj-1/certificates' && init?.method === 'POST') {
        storedCerts = [draftCert];
        return { ok: true, status: 201, json: async () => draftCert } as Response;
      }

      if (url === '/api/projects/prj-1/certificates/cert-1/issue' && init?.method === 'POST') {
        storedCerts = [issuedCert];
        return { ok: true, status: 200, json: async () => issuedCert } as Response;
      }

      if (url === '/api/projects/prj-1/certificates/cert-1/triplicate-payload') {
        return {
          ok: true,
          status: 200,
          json: async () => ({
            studioName: 'Estudio Arq Demo',
            studioRegistration: 'CPAU 12345',
            studioAddress: 'Av. Libertador 1000',
            projectCode: 'PRY-2026-001',
            projectName: 'Edificio Certificación',
            projectLocation: 'Belgrano',
            clientName: 'Comitente Cert',
            clientTaxId: '30-70000000-1',
            certificate: issuedCert,
            copies: [
              {
                copyNumber: 1,
                copyLabel: 'ORIGINAL',
                recipientLabel: 'Ejemplar para Comitente',
                signatureBlocks: [
                  { roleTitle: 'COMITENTE', counterpartyName: 'Comitente Cert', clarificationLine: 'Firma' },
                  { roleTitle: 'DIRECCIÓN TÉCNICA / ARQUITECTO', counterpartyName: 'Estudio Arq Demo', clarificationLine: 'Firma' },
                  { roleTitle: 'CONTRATISTA / EJECUTOR', counterpartyName: 'Contratista', clarificationLine: 'Firma' },
                ],
              },
              {
                copyNumber: 2,
                copyLabel: 'DUPLICADO',
                recipientLabel: 'Ejemplar para Dirección Técnica',
                signatureBlocks: [
                  { roleTitle: 'COMITENTE', counterpartyName: 'Comitente Cert', clarificationLine: 'Firma' },
                  { roleTitle: 'DIRECCIÓN TÉCNICA / ARQUITECTO', counterpartyName: 'Estudio Arq Demo', clarificationLine: 'Firma' },
                  { roleTitle: 'CONTRATISTA / EJECUTOR', counterpartyName: 'Contratista', clarificationLine: 'Firma' },
                ],
              },
              {
                copyNumber: 3,
                copyLabel: 'TRIPLICADO',
                recipientLabel: 'Ejemplar para Contratista',
                signatureBlocks: [
                  { roleTitle: 'COMITENTE', counterpartyName: 'Comitente Cert', clarificationLine: 'Firma' },
                  { roleTitle: 'DIRECCIÓN TÉCNICA / ARQUITECTO', counterpartyName: 'Estudio Arq Demo', clarificationLine: 'Firma' },
                  { roleTitle: 'CONTRATISTA / EJECUTOR', counterpartyName: 'Contratista', clarificationLine: 'Firma' },
                ],
              },
            ],
          }),
        } as Response;
      }

      return { ok: true, status: 200, json: async () => ({}) } as Response;
    });

    render(<CertificatesModule openNewCertificateNonce={0} onNotify={onNotify} />);

    await waitFor(() => {
      expect(screen.getByRole('button', { name: /\+ Nuevo Certificado de Obra/i })).toBeEnabled();
    });

    // Step 1 -> Step 2
    fireEvent.click(screen.getByRole('button', { name: /\+ Nuevo Certificado de Obra/i }));
    await waitFor(() => {
      expect(screen.getByRole('button', { name: /Paso 2: Seleccionar ítems/i })).toBeEnabled();
    });
    fireEvent.click(screen.getByRole('button', { name: /Paso 2: Seleccionar ítems/i }));

    await waitFor(() => {
      expect(screen.getByText('R01.01.001')).toBeInTheDocument();
    });

    // Enter 40 m2 -> Step 3
    fireEvent.change(screen.getByLabelText(/Cantidad Período \(R01\.01\.001\)/i), {
      target: { value: '40.0000' },
    });
    fireEvent.click(screen.getByRole('button', { name: /Paso 3: Calcular y Revisar/i }));

    await waitFor(() => {
      expect(screen.getByLabelText('Revisión de totales del certificado')).toBeInTheDocument();
      expect(screen.getByText('CERT-001')).toBeInTheDocument();
    });

    // Issue certificate
    fireEvent.click(screen.getByRole('button', { name: 'Emitir Certificado' }));

    await waitFor(() => {
      expect(onNotify).toHaveBeenCalledWith('CERT-EM', expect.stringContaining('CERT-001'));
      expect(screen.getByRole('button', { name: 'Vista Previa Triplicado' })).toBeInTheDocument();
    });

    // Open Triplicate Preview Modal
    fireEvent.click(screen.getByRole('button', { name: 'Vista Previa Triplicado' }));
    await waitFor(() => {
      expect(screen.getByText('ORIGINAL')).toBeInTheDocument();
      expect(screen.getByText('DUPLICADO')).toBeInTheDocument();
      expect(screen.getByText('TRIPLICADO')).toBeInTheDocument();
      expect(screen.getAllByText('COMITENTE')).toHaveLength(3);
      expect(screen.getAllByText('DIRECCIÓN TÉCNICA / ARQUITECTO')).toHaveLength(3);
      expect(screen.getAllByText('CONTRATISTA / EJECUTOR')).toHaveLength(3);
    });
  });
});
