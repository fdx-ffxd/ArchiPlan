import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import * as certificateService from '../../services/certificateService';
import * as exportService from '../../services/exportService';
import * as projectService from '../../services/projectService';
import type { WorkCertificate } from '../../types/certificates';
import type { ProjectDetail, ProjectSummary } from '../../types/projects';
import { ExportModule } from './ExportModule';

vi.mock('../../services/projectService');
vi.mock('../../services/certificateService');
vi.mock('../../services/exportService');

const mockProjectSummary: ProjectSummary = {
  id: 'prj-1',
  code: 'PRY-2026-001',
  name: 'Casa Palermo',
  location: 'CABA',
  coveredAreaM2: 220,
  semiCoveredAreaM2: 40,
  clientName: 'Comitente SRL',
  activeVersionId: 'ver-1',
  activeVersionCode: 'v1',
  activeVersionType: 'BASE',
  activeVersionStatus: 'CONGELADO',
  baseCurrencyCode: 'ARS',
  secondaryCurrencyCode: 'USD',
  directTotal: 800000,
  versionCount: 1,
  createdAtUtc: '2026-12-01T00:00:00Z',
};

const mockProjectDetail: ProjectDetail = {
  id: 'prj-1',
  code: 'PRY-2026-001',
  name: 'Casa Palermo',
  location: 'CABA',
  coveredAreaM2: 220,
  semiCoveredAreaM2: 40,
  clientName: 'Comitente SRL',
  clientTaxId: '30-70000000-1',
  clientAddress: null,
  clientContact: null,
  executionTermDays: 180,
  offerValidityDays: 30,
  paymentTerms: 'Mensual',
  exclusions: '',
  technicalNotes: '',
  createdAtUtc: '2026-12-01T00:00:00Z',
  selectedVersion: {
    id: 'ver-1',
    projectId: 'prj-1',
    versionNumber: 1,
    versionCode: 'v1',
    type: 'BASE',
    status: 'CONGELADO',
    baseVersionId: null,
    issuedAtUtc: '2026-12-01T00:00:00Z',
    baseCurrencyCode: 'ARS',
    secondaryCurrencyCode: 'USD',
    frozenHashSha256: 'AAA',
    directTotal: 800000,
    createdAtUtc: '2026-12-01T00:00:00Z',
    chapters: [],
  },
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
      frozenHashSha256: 'AAA',
      directTotal: 800000,
      createdAtUtc: '2026-12-01T00:00:00Z',
    },
  ],
};

const mockCert: WorkCertificate = {
  id: 'cert-1',
  projectId: 'prj-1',
  budgetVersionId: 'ver-1',
  sequenceNumber: 1,
  certificateNumber: 'CERT-001',
  periodStart: '2027-01-01',
  periodEnd: '2027-01-31',
  issueDate: '2027-02-01',
  status: 'EMITIDO',
  baseCurrencyCode: 'ARS',
  secondaryCurrencyCode: 'USD',
  appliedExchangeRateValue: 1000,
  appliedExchangeRateDate: '2027-01-31',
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
  directCurrentPeriodAmount: 320000,
  directAccumulatedAmount: 320000,
  proportionalIndirectsAmount: 48000,
  proportionalFeesAmount: 36800,
  subtotalBeforeAdjustment: 404800,
  indexAdjustmentAmount: 0,
  grossCurrentPeriodAmount: 404800,
  retentionFundAmount: 20240,
  advanceDeductionAmount: 0,
  netPayablePrimary: 384560,
  netPayableSecondary: 384.56,
  overallPreviousPercent: 0,
  overallCurrentPercent: 40,
  overallAccumulatedPercent: 40,
  frozenHashSha256: 'BBB',
  issuedAtUtc: '2027-02-01T00:00:00Z',
  voidedAtUtc: null,
  voidReason: null,
  createdAtUtc: '2027-02-01T00:00:00Z',
  lines: [],
};

describe('ExportModule', () => {
  beforeEach(() => {
    vi.resetAllMocks();
    vi.mocked(projectService.fetchProjects).mockResolvedValue([mockProjectSummary]);
    vi.mocked(projectService.fetchProjectDetail).mockResolvedValue(mockProjectDetail);
    vi.mocked(certificateService.fetchCertificates).mockResolvedValue([mockCert]);
    vi.mocked(exportService.downloadClientBudgetPdf).mockResolvedValue(
      'PRY-2026-001_v1_Presupuesto_Cliente.pdf',
    );
    vi.mocked(exportService.downloadProfessionalBudgetPdf).mockResolvedValue(
      'PRY-2026-001_v1_Presupuesto_Profesional.pdf',
    );
    vi.mocked(exportService.downloadProfessionalExcel).mockResolvedValue(
      'PRY-2026-001_v1_Presupuesto_Profesional.xlsx',
    );
    vi.mocked(exportService.downloadTriplicateCertificatePdf).mockResolvedValue(
      'PRY-2026-001_CERT-001_Triplicado.pdf',
    );
  });

  it('renderiza las 4 tarjetas de entregables y dispara las descargas correspondientes', async () => {
    const onNotify = vi.fn();
    render(
      <ExportModule
        initialProjectId="prj-1"
        initialVersionId="ver-1"
        triggerPdfClientNonce={0}
        triggerPdfProfessionalNonce={0}
        triggerExcelNonce={0}
        onNotify={onNotify}
      />,
    );

    await waitFor(() => {
      expect(screen.getByRole('button', { name: 'Descargar Certificado Triplicado' })).toBeEnabled();
    });

    fireEvent.click(screen.getByRole('button', { name: 'Descargar PDF Cliente' }));
    await waitFor(() => {
      expect(exportService.downloadClientBudgetPdf).toHaveBeenCalledWith('prj-1', 'ver-1');
    });

    fireEvent.click(screen.getByRole('button', { name: 'Descargar PDF Profesional' }));
    await waitFor(() => {
      expect(exportService.downloadProfessionalBudgetPdf).toHaveBeenCalledWith('prj-1', 'ver-1');
    });

    fireEvent.click(screen.getByRole('button', { name: 'Descargar Excel (.xlsx)' }));
    await waitFor(() => {
      expect(exportService.downloadProfessionalExcel).toHaveBeenCalledWith('prj-1', 'ver-1');
    });

    fireEvent.click(screen.getByRole('button', { name: 'Descargar Certificado Triplicado' }));
    await waitFor(() => {
      expect(exportService.downloadTriplicateCertificatePdf).toHaveBeenCalledWith('prj-1', 'cert-1');
    });

    expect(onNotify).toHaveBeenCalledTimes(4);
  });

  it('muestra un mensaje de error claro cuando falla la generación del archivo', async () => {
    vi.mocked(exportService.downloadProfessionalExcel).mockRejectedValueOnce(
      new Error('Fallo de generación Excel'),
    );

    render(
      <ExportModule
        initialProjectId="prj-1"
        initialVersionId="ver-1"
        triggerPdfClientNonce={0}
        triggerPdfProfessionalNonce={0}
        triggerExcelNonce={0}
        onNotify={() => undefined}
      />,
    );

    await waitFor(() => {
      expect(screen.getByRole('button', { name: 'Descargar Excel (.xlsx)' })).toBeEnabled();
    });

    fireEvent.click(screen.getByRole('button', { name: 'Descargar Excel (.xlsx)' }));

    await waitFor(() => {
      expect(screen.getByRole('alert')).toHaveTextContent('Fallo de generación Excel');
    });
  });
});
