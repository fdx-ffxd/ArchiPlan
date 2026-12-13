import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ActualExpenseModal } from './ActualExpenseModal';
import { VarianceReportPanel } from './VarianceReportPanel';

describe('Fase 10: Control Real, Pagos y Desviaciones / Desperdicios', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('permite registrar un pago / consumo real desde ActualExpenseModal', async () => {
    const onChanged = vi.fn();
    let storedExpenses: unknown[] = [];

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.startsWith('/api/projects/prj-1/actual-expenses') && (!init?.method || init.method === 'GET')) {
        return { ok: true, status: 200, json: async () => storedExpenses } as Response;
      }
      if (url === '/api/projects/prj-1/actual-expenses' && init?.method === 'POST') {
        const created = {
          id: 'exp-1',
          projectId: 'prj-1',
          budgetVersionId: 'ver-1',
          projectItemId: 'itm-1',
          projectItemResourceId: 'res-1',
          paymentDate: '2026-12-12',
          supplierId: null,
          supplierName: 'Corralón Norte',
          invoiceNumber: 'FC-0001',
          actualQuantity: 120,
          paidAmount: 1200000,
          currencyCode: 'ARS',
          appliedExchangeRate: 1200,
          category: 'MATERIAL',
          notes: null,
          createdAtUtc: '2026-12-12T10:00:00Z',
        };
        storedExpenses = [created];
        return { ok: true, status: 201, json: async () => created } as Response;
      }
      return { ok: true, status: 200, json: async () => ({}) } as Response;
    });

    render(
      <ActualExpenseModal
        projectId="prj-1"
        versionId="ver-1"
        itemId="itm-1"
        itemCode="R01.01.001"
        itemName="Muro portante"
        baseCurrencyCode="ARS"
        secondaryCurrencyCode="USD"
        defaultExchangeRate={1200}
        apuLines={[
          {
            id: 'res-1',
            sourceCatalogResourceId: null,
            resourceCode: 'MAT-0001',
            resourceType: 'Material',
            resourceName: 'Cemento Portland',
            unit: 'bol',
            currencyCode: 'ARS',
            nativeUnitPrice: 10000,
            unitPriceInBaseCurrency: 10000,
            unitPriceInSecondaryCurrency: 8.3333,
            consumptionPerUnit: 1,
            theoreticalWastePercent: 10,
            effectiveQuantity: 1.1,
            lineDirectCost: 11000,
            lineDirectCostSecondary: 9.1667,
          },
        ]}
        onClose={() => undefined}
        onChanged={onChanged}
      />,
    );

    fireEvent.change(screen.getByLabelText(/Insumo del APU/i), { target: { value: 'res-1' } });
    fireEvent.change(screen.getByLabelText(/Comprobante \/ Factura/i), {
      target: { value: 'FC-0001' },
    });
    fireEvent.change(screen.getByLabelText(/Cantidad real consumida/i), {
      target: { value: '120.0000' },
    });
    fireEvent.change(screen.getByLabelText(/Monto efectivamente abonado/i), {
      target: { value: '1200000.0000' },
    });

    fireEvent.click(screen.getByRole('button', { name: /\+ Registrar Pago \/ Consumo Real/i }));

    await waitFor(() => {
      expect(onChanged).toHaveBeenCalledWith('REAL', expect.stringContaining('R01.01.001'));
      expect(screen.getByText(/FC-0001/i)).toBeInTheDocument();
    });
  });

  it('renderiza KPIs monocromáticos, etiquetas [SOBRECOSTO] / [AHORRO] y comparativo de desperdicio teórico vs real', async () => {
    const report = {
      projectId: 'prj-1',
      budgetVersionId: 'ver-1',
      versionCode: 'v1',
      status: 'CONGELADO',
      baseCurrencyCode: 'ARS',
      secondaryCurrencyCode: 'USD',
      appliedExchangeRateValue: 1200,
      appliedExchangeRateDate: '2026-12-01',
      budgetedTotalPrimary: 1650000,
      budgetedTotalSecondary: 1375,
      actualPaidTotalPrimary: 1720000,
      actualPaidTotalSecondary: 1433.3333,
      economicVariancePrimary: 70000,
      economicVarianceSecondary: 58.3333,
      economicVariancePercent: 4.2424,
      varianceStatus: 'SOBRECOSTO',
      totalExcessWasteImpactPrimary: 100000,
      totalExcessWasteImpactSecondary: 83.3333,
      totalExpensesCount: 2,
      chapters: [
        {
          chapterId: 'ch-1',
          code: 'R01',
          name: 'Albañilería',
          budgetedAmountPrimary: 1650000,
          budgetedAmountSecondary: 1375,
          actualPaidAmountPrimary: 1720000,
          actualPaidAmountSecondary: 1433.3333,
          economicVariancePrimary: 70000,
          economicVarianceSecondary: 58.3333,
          economicVariancePercent: 4.2424,
          varianceStatus: 'SOBRECOSTO',
          subChapters: [
            {
              subChapterId: 'sub-1',
              code: 'R01.01',
              name: 'Muros',
              budgetedAmountPrimary: 1650000,
              budgetedAmountSecondary: 1375,
              actualPaidAmountPrimary: 1720000,
              actualPaidAmountSecondary: 1433.3333,
              economicVariancePrimary: 70000,
              economicVarianceSecondary: 58.3333,
              economicVariancePercent: 4.2424,
              varianceStatus: 'SOBRECOSTO',
              items: [
                {
                  itemId: 'itm-1',
                  code: 'R01.01.001',
                  name: 'Muro portante',
                  unit: 'm2',
                  takeoffQuantity: 100,
                  budgetedAmountPrimary: 1100000,
                  budgetedAmountSecondary: 916.6667,
                  actualPaidAmountPrimary: 1200000,
                  actualPaidAmountSecondary: 1000,
                  economicVariancePrimary: 100000,
                  economicVarianceSecondary: 83.3333,
                  economicVariancePercent: 9.0909,
                  varianceStatus: 'SOBRECOSTO',
                  expenseCount: 1,
                  resourceWasteVariances: [
                    {
                      itemId: 'itm-1',
                      itemCode: 'R01.01.001',
                      resourceId: 'res-1',
                      resourceCode: 'MAT-0001',
                      resourceType: 'Material',
                      resourceName: 'Cemento Portland',
                      unit: 'bol',
                      theoreticalNetQuantity: 100,
                      theoreticalWasteQuantity: 10,
                      theoreticalGrossQuantity: 110,
                      theoreticalWastePercent: 10,
                      actualConsumedQuantity: 120,
                      actualWasteQuantity: 20,
                      actualWastePercent: 20,
                      excessWasteDeviation: 10,
                      budgetedUnitPriceBase: 10000,
                      actualUnitPriceBase: 10000,
                      budgetedResourceCostPrimary: 1100000,
                      actualPaidResourcePrimary: 1200000,
                      excessWasteEconomicImpactPrimary: 100000,
                      excessWasteEconomicImpactSecondary: 83.3333,
                    },
                  ],
                },
                {
                  itemId: 'itm-2',
                  code: 'R01.01.002',
                  name: 'Revoque grueso',
                  unit: 'm2',
                  takeoffQuantity: 50,
                  budgetedAmountPrimary: 550000,
                  budgetedAmountSecondary: 458.3333,
                  actualPaidAmountPrimary: 520000,
                  actualPaidAmountSecondary: 433.3333,
                  economicVariancePrimary: -30000,
                  economicVarianceSecondary: -25,
                  economicVariancePercent: -5.4545,
                  varianceStatus: 'AHORRO',
                  expenseCount: 1,
                  resourceWasteVariances: [],
                },
              ],
            },
          ],
        },
      ],
      allResourceWasteVariances: [
        {
          itemId: 'itm-1',
          itemCode: 'R01.01.001',
          resourceId: 'res-1',
          resourceCode: 'MAT-0001',
          resourceType: 'Material',
          resourceName: 'Cemento Portland',
          unit: 'bol',
          theoreticalNetQuantity: 100,
          theoreticalWasteQuantity: 10,
          theoreticalGrossQuantity: 110,
          theoreticalWastePercent: 10,
          actualConsumedQuantity: 120,
          actualWasteQuantity: 20,
          actualWastePercent: 20,
          excessWasteDeviation: 10,
          budgetedUnitPriceBase: 10000,
          actualUnitPriceBase: 10000,
          budgetedResourceCostPrimary: 1100000,
          actualPaidResourcePrimary: 1200000,
          excessWasteEconomicImpactPrimary: 100000,
          excessWasteEconomicImpactSecondary: 83.3333,
        },
      ],
    };

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.endsWith('/variance-report')) {
        return { ok: true, status: 200, json: async () => report } as Response;
      }
      if (url.endsWith('/tree')) {
        return {
          ok: true,
          status: 200,
          json: async () => ({
            appliedExchangeRateType: 'MEP',
            chapters: [],
          }),
        } as Response;
      }
      return { ok: true, status: 200, json: async () => ({}) } as Response;
    });

    render(
      <VarianceReportPanel
        projectId="prj-1"
        versionId="ver-1"
        currencyMode="LOCAL"
        onCurrencyModeChange={() => undefined}
        onNotify={() => undefined}
      />,
    );

    await waitFor(() => {
      expect(screen.getAllByText('[SOBRECOSTO]').length).toBeGreaterThan(0);
      expect(screen.getByText('[AHORRO]')).toBeInTheDocument();
      expect(screen.getByText(/Comparativo Desperdicio Teórico vs\. Desperdicio Real/i)).toBeInTheDocument();
      expect(screen.getByText('MAT-0001')).toBeInTheDocument();
      expect(screen.getByText('20,00%')).toBeInTheDocument();
    });
  });
});
