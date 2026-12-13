import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { useState } from 'react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { BudgetViewMode } from '../../types/financials';
import { BudgetModule } from '../budget/BudgetModule';
import { IndirectAndFeesModal } from './IndirectAndFeesModal';

function ViewModeHarness() {
  const [mode, setMode] = useState<BudgetViewMode>('PROFESSIONAL');
  return (
    <div>
      <button type="button" onClick={() => setMode('PROFESSIONAL')}>
        Conmutar Vista Profesional
      </button>
      <button type="button" onClick={() => setMode('CLIENT')}>
        Conmutar Vista Cliente
      </button>
      <BudgetModule viewMode={mode} onNotify={() => undefined} />
    </div>
  );
}

describe('Fase 08: Costos Indirectos, Honorarios y Blindaje Vista Cliente', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('permite operar el modal de Indirectos y Honorarios (% vs Global Fijo)', async () => {
    const onUpdated = vi.fn();

    const baseSummary = {
      directBudget: {
        budgetVersionId: 'ver-1',
        projectId: 'prj-1',
        versionCode: 'v1',
        type: 'BASE',
        status: 'BORRADOR',
        baseCurrencyCode: 'ARS',
        secondaryCurrencyCode: 'USD',
        displayCurrencyCode: 'ARS',
        exchangeRateId: 'fx-1',
        appliedExchangeRateValue: 1200,
        appliedExchangeRateDate: '2026-12-01',
        appliedExchangeRateType: 'MEP',
        appliedExchangeRateSourceNote: null,
        materialsDirectTotal: 600000,
        laborDirectTotal: 400000,
        equipmentDirectTotal: 0,
        subcontractDirectTotal: 0,
        projectDirectTotal: 1000000,
        totalPrimaryCurrency: 1000000,
        totalSecondaryCurrency: 833.3333,
        materialsDirectTotalSecondary: 500,
        laborDirectTotalSecondary: 333.3333,
        equipmentDirectTotalSecondary: 0,
        subcontractDirectTotalSecondary: 0,
        chapters: [],
      },
      indirectCostItems: [],
      feeConfig: {
        feeMode: 'PERCENTAGE',
        feeBase: 'DIRECT_PLUS_INDIRECT',
        feeValue: 0,
        pensionContributionMode: 'PERCENTAGE_OF_FEES',
        pensionContributionValue: 0,
        collegeContributionMode: 'PERCENTAGE_OF_FEES',
        collegeContributionValue: 0,
        clientGlobalIndirectLabel: 'Costos Indirectos, Gastos Generales y Gestión de Obra',
        showFeesAndContributionsInClientView: true,
      },
      directTotalPrimary: 1000000,
      directTotalSecondary: 833.3333,
      indirectTotalPrimary: 0,
      indirectTotalSecondary: 0,
      workSubtotalPrimary: 1000000,
      workSubtotalSecondary: 833.3333,
      professionalFeesPrimary: 0,
      professionalFeesSecondary: 0,
      pensionContributionPrimary: 0,
      pensionContributionSecondary: 0,
      collegeContributionPrimary: 0,
      collegeContributionSecondary: 0,
      totalFeesAndContributionsPrimary: 0,
      totalFeesAndContributionsSecondary: 0,
      grandTotalPrimary: 1000000,
      grandTotalSecondary: 833.3333,
    };

    const withIndirect = {
      ...baseSummary,
      indirectCostItems: [
        {
          id: 'ind-1',
          code: 'IND-01',
          category: 'BENEFICIO',
          description: 'Beneficio Privado Estudio',
          calculationMode: 'PERCENTAGE_OF_DIRECT',
          value: 15,
          applicationOrder: 1,
          baseAmountAppliedPrimary: 1000000,
          calculatedAmountPrimary: 150000,
          calculatedAmountSecondary: 125,
          cumulativeSubtotalAfterPrimary: 1150000,
        },
      ],
      indirectTotalPrimary: 150000,
      workSubtotalPrimary: 1150000,
      grandTotalPrimary: 1150000,
    };

    const withFees = {
      ...withIndirect,
      feeConfig: {
        ...withIndirect.feeConfig,
        feeMode: 'FIXED_GLOBAL',
        feeValue: 200000,
      },
      professionalFeesPrimary: 200000,
      totalFeesAndContributionsPrimary: 200000,
      grandTotalPrimary: 1350000,
    };

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.endsWith('/professional-summary')) {
        return { ok: true, status: 200, json: async () => baseSummary } as Response;
      }
      if (url.endsWith('/indirect-costs') && init?.method === 'POST') {
        return { ok: true, status: 201, json: async () => withIndirect } as Response;
      }
      if (url.endsWith('/professional-fees') && init?.method === 'PUT') {
        return { ok: true, status: 200, json: async () => withFees } as Response;
      }
      return { ok: true, status: 200, json: async () => ({}) } as Response;
    });

    render(
      <IndirectAndFeesModal
        projectId="prj-1"
        versionId="ver-1"
        onClose={() => undefined}
        onUpdated={onUpdated}
      />,
    );

    await waitFor(() => {
      expect(screen.getByText(/1\. Desglose de Costos Indirectos/i)).toBeInTheDocument();
    });

    fireEvent.change(screen.getByLabelText('Categoría'), { target: { value: 'BENEFICIO' } });
    fireEvent.change(screen.getByLabelText('Descripción interna'), {
      target: { value: 'Beneficio Privado Estudio' },
    });
    fireEvent.change(screen.getByLabelText('Valor indirecto (%)'), { target: { value: '15.0000' } });
    fireEvent.click(screen.getByRole('button', { name: /\+ Agregar línea indirecta/i }));

    await waitFor(() => {
      expect(screen.getByText(/IND-01/i)).toBeInTheDocument();
      expect(screen.getByText(/Beneficio Privado Estudio/i)).toBeInTheDocument();
    });

    // Switch honorarios mode to FIXED_GLOBAL and save
    fireEvent.change(screen.getByLabelText('Modo Honorarios'), {
      target: { value: 'FIXED_GLOBAL' },
    });
    fireEvent.change(screen.getByLabelText(/Honorarios \(ARS\)/i), {
      target: { value: '200000.0000' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Guardar Honorarios y Aportes' }));

    await waitFor(() => {
      expect(onUpdated).toHaveBeenCalledWith(
        expect.objectContaining({ grandTotalPrimary: 1350000 }),
        'FEE',
        expect.any(String),
      );
    });
  });

  it('al conmutar a Vista Cliente consulta exclusivamente /client-view y oculta todo detalle interno de indirectos y APUs', async () => {
    const calledUrls: string[] = [];

    const proTree = {
      budgetVersionId: 'ver-1',
      projectId: 'prj-1',
      versionCode: 'v1',
      type: 'BASE',
      status: 'BORRADOR',
      baseCurrencyCode: 'ARS',
      secondaryCurrencyCode: 'USD',
      displayCurrencyCode: 'ARS',
      exchangeRateId: 'fx-1',
      appliedExchangeRateValue: 1200,
      appliedExchangeRateDate: '2026-12-01',
      appliedExchangeRateType: 'MEP',
      appliedExchangeRateSourceNote: null,
      materialsDirectTotal: 600000,
      laborDirectTotal: 400000,
      equipmentDirectTotal: 0,
      subcontractDirectTotal: 0,
      projectDirectTotal: 1000000,
      totalPrimaryCurrency: 1000000,
      totalSecondaryCurrency: 833.3333,
      materialsDirectTotalSecondary: 500,
      laborDirectTotalSecondary: 333.3333,
      equipmentDirectTotalSecondary: 0,
      subcontractDirectTotalSecondary: 0,
      chapters: [
        {
          id: 'ch-1',
          budgetVersionId: 'ver-1',
          code: 'R01',
          name: 'Mampostería',
          description: null,
          sortOrder: 1,
          chapterDirectTotal: 1000000,
          chapterDirectTotalSecondary: 833.3333,
          incidencePercent: 100,
          subChapters: [
            {
              id: 'sub-1',
              chapterId: 'ch-1',
              code: 'R01.01',
              name: 'Muros',
              description: null,
              sortOrder: 1,
              subChapterDirectTotal: 1000000,
              subChapterDirectTotalSecondary: 833.3333,
              incidencePercent: 100,
              items: [
                {
                  id: 'itm-1',
                  subChapterId: 'sub-1',
                  sourceCatalogItemId: null,
                  code: 'R01.01.001',
                  name: 'Muro portante 18 cm',
                  unit: 'm2',
                  takeoffQuantity: 100,
                  technicalDescription: 'Muro ejecutado',
                  sortOrder: 1,
                  materialsUnitCost: 6000,
                  laborUnitCost: 4000,
                  equipmentUnitCost: 0,
                  subcontractUnitCost: 0,
                  itemDirectUnitCost: 10000,
                  itemDirectUnitCostSecondary: 8.3333,
                  itemDirectTotal: 1000000,
                  itemDirectTotalSecondary: 833.3333,
                  incidencePercent: 100,
                  lines: [],
                },
              ],
            },
          ],
        },
      ],
    };

    const clientView = {
      budgetVersionId: 'ver-1',
      projectId: 'prj-1',
      versionCode: 'v1',
      type: 'BASE',
      status: 'BORRADOR',
      baseCurrencyCode: 'ARS',
      secondaryCurrencyCode: 'USD',
      displayCurrencyCode: 'ARS',
      appliedExchangeRateValue: 1200,
      appliedExchangeRateDate: '2026-12-01',
      appliedExchangeRateType: 'MEP',
      directWorkTotalPrimary: 1000000,
      directWorkTotalSecondary: 833.3333,
      globalIndirectCostItem: {
        code: 'IND-GLOBAL',
        label: 'Costos Indirectos, Gastos Generales y Gestión de Obra',
        amountPrimary: 250000,
        amountSecondary: 208.3333,
        incidencePercent: 20,
      },
      workSubtotalPrimary: 1250000,
      workSubtotalSecondary: 1041.6666,
      feesAndContributions: {
        professionalFeesPrimary: 125000,
        professionalFeesSecondary: 104.1667,
        pensionContributionPrimary: 22500,
        pensionContributionSecondary: 18.75,
        collegeContributionPrimary: 12500,
        collegeContributionSecondary: 10.4167,
        totalPrimary: 160000,
        totalSecondary: 133.3334,
      },
      clientGrandTotalPrimary: 1410000,
      clientGrandTotalSecondary: 1175,
      chapters: [
        {
          id: 'ch-1',
          code: 'R01',
          name: 'Mampostería',
          description: null,
          subtotalPrimary: 1000000,
          subtotalSecondary: 833.3333,
          incidencePercent: 100,
          subChapters: [
            {
              id: 'sub-1',
              code: 'R01.01',
              name: 'Muros',
              description: null,
              subtotalPrimary: 1000000,
              subtotalSecondary: 833.3333,
              incidencePercent: 100,
              items: [
                {
                  id: 'itm-1',
                  code: 'R01.01.001',
                  name: 'Muro portante 18 cm',
                  unit: 'm2',
                  takeoffQuantity: 100,
                  technicalDescription: 'Muro ejecutado',
                  unitPricePrimary: 10000,
                  unitPriceSecondary: 8.3333,
                  subtotalPrimary: 1000000,
                  subtotalSecondary: 833.3333,
                  incidencePercent: 100,
                },
              ],
            },
          ],
        },
      ],
    };

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = typeof input === 'string' ? input : input.toString();
      calledUrls.push(url);

      if (url === '/api/projects') {
        return {
          ok: true,
          status: 200,
          json: async () => [
            {
              id: 'prj-1',
              code: 'PRY-2026-001',
              name: 'Casa Blindada',
              location: 'Olivos',
              coveredAreaM2: 200,
              semiCoveredAreaM2: 20,
              clientName: 'Cliente SA',
              activeVersionId: 'ver-1',
              activeVersionCode: 'v1',
              activeVersionType: 'BASE',
              activeVersionStatus: 'BORRADOR',
              baseCurrencyCode: 'ARS',
              secondaryCurrencyCode: 'USD',
              directTotal: 1000000,
              versionCount: 1,
              createdAtUtc: '2026-12-01T00:00:00Z',
            },
          ],
        } as Response;
      }
      if (url.startsWith('/api/projects/prj-1') && !url.includes('/versions/')) {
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
                status: 'BORRADOR',
                baseVersionId: null,
                issuedAtUtc: null,
                baseCurrencyCode: 'ARS',
                secondaryCurrencyCode: 'USD',
                frozenHashSha256: null,
                directTotal: 1000000,
                createdAtUtc: '2026-12-01T00:00:00Z',
              },
            ],
            selectedVersion: { id: 'ver-1' },
          }),
        } as Response;
      }
      if (url === '/api/projects/prj-1/versions/ver-1/tree') {
        return { ok: true, status: 200, json: async () => proTree } as Response;
      }
      if (url === '/api/projects/prj-1/versions/ver-1/client-view') {
        return { ok: true, status: 200, json: async () => clientView } as Response;
      }

      return { ok: true, status: 200, json: async () => ({}) } as Response;
    });

    render(<ViewModeHarness />);

    await waitFor(() => {
      expect(screen.getByText('Materiales (MAT)')).toBeInTheDocument();
      expect(screen.getByRole('button', { name: /APU/i })).toBeInTheDocument();
    });

    calledUrls.length = 0;

    // Switch to Vista Cliente
    fireEvent.click(screen.getByRole('button', { name: 'Conmutar Vista Cliente' }));

    await waitFor(() => {
      expect(screen.getByText(/VISTA CLIENTE · PRESENTACIÓN COMERCIAL BLINDADA/i)).toBeInTheDocument();
      expect(screen.getByText('IND-GLOBAL')).toBeInTheDocument();
      expect(
        screen.getAllByText(/Costos Indirectos, Gastos Generales y Gestión de Obra/i).length,
      ).toBeGreaterThan(0);
    });

    // Assert network isolation: ONLY /client-view was fetched, NEVER /tree or /professional-summary
    expect(calledUrls).toContain('/api/projects/prj-1/versions/ver-1/client-view');
    expect(calledUrls.some((u) => u.includes('/tree') || u.includes('/professional-summary'))).toBe(
      false,
    );

    // Assert visual shield: NO APU buttons, NO MAT/MO breakdown, NO individual indirects
    expect(screen.queryByText('Materiales (MAT)')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /APU/i })).not.toBeInTheDocument();
    expect(screen.queryByText('IND-01')).not.toBeInTheDocument();
  });
});
