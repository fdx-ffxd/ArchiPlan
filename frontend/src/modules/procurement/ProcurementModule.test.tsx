import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ResourceExplosionView } from './ResourceExplosionView';
import { SuppliersModule } from './SuppliersModule';

describe('Fase 09: Explosión de Insumos y Proveedores Comparativos', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('filtra la explosión de insumos por categoría y despliega la trazabilidad de ítems', async () => {
    const allExplosion = {
      budgetVersionId: 'ver-1',
      projectId: 'prj-1',
      versionCode: 'v1',
      status: 'BORRADOR',
      baseCurrencyCode: 'ARS',
      secondaryCurrencyCode: 'USD',
      appliedExchangeRateValue: 1200,
      appliedExchangeRateDate: '2026-12-01',
      appliedExchangeRateType: 'MEP',
      materialsTotalBase: 210000,
      materialsTotalSecondary: 175,
      laborTotalBase: 100000,
      laborTotalSecondary: 83.3333,
      laborTotalQuantity: 20,
      equipmentTotalBase: 0,
      equipmentTotalSecondary: 0,
      subcontractTotalBase: 0,
      subcontractTotalSecondary: 0,
      projectDirectTotalBase: 310000,
      projectDirectTotalSecondary: 258.3333,
      explodedTotalBase: 310000,
      explodedTotalSecondary: 258.3333,
      resources: [
        {
          resourceCode: 'MAT-0001',
          resourceType: 'Material',
          resourceName: 'Cemento Portland',
          unit: 'bol',
          netQuantity: 20,
          wasteQuantity: 1,
          grossQuantity: 21,
          weightedUnitPriceBase: 10000,
          totalCostBase: 210000,
          totalCostSecondary: 175,
          incidencePercent: 67.7419,
          cumulativeIncidencePercent: 67.7419,
          abcClass: 'A',
          participations: [
            {
              itemId: 'itm-1',
              itemCode: 'R01.01.001',
              itemName: 'Muro 18',
              itemUnit: 'm2',
              itemTakeoffQuantity: 10,
              consumptionPerUnit: 1,
              theoreticalWastePercent: 10,
              netQuantity: 10,
              wasteQuantity: 1,
              grossQuantity: 11,
              nativeCurrencyCode: 'ARS',
              nativeUnitPrice: 10000,
              unitPriceInBaseCurrency: 10000,
              costBase: 110000,
              costSecondary: 91.6667,
            },
          ],
        },
        {
          resourceCode: 'MO-0001',
          resourceType: 'Labor',
          resourceName: 'Oficial Albañil',
          unit: 'hh',
          netQuantity: 20,
          wasteQuantity: 0,
          grossQuantity: 20,
          weightedUnitPriceBase: 5000,
          totalCostBase: 100000,
          totalCostSecondary: 83.3333,
          incidencePercent: 32.2581,
          cumulativeIncidencePercent: 100,
          abcClass: 'B',
          participations: [],
        },
      ],
    };

    const matOnlyExplosion = {
      ...allExplosion,
      explodedTotalBase: 210000,
      resources: [allExplosion.resources[0]],
    };

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url === '/api/projects') {
        return {
          ok: true,
          status: 200,
          json: async () => [
            {
              id: 'prj-1',
              code: 'PRY-2026-001',
              name: 'Obra Compras',
              location: 'Tigre',
              coveredAreaM2: 200,
              semiCoveredAreaM2: 20,
              clientName: 'Cliente',
              activeVersionId: 'ver-1',
              activeVersionCode: 'v1',
              activeVersionType: 'BASE',
              activeVersionStatus: 'BORRADOR',
              baseCurrencyCode: 'ARS',
              secondaryCurrencyCode: 'USD',
              directTotal: 310000,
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
                directTotal: 310000,
                createdAtUtc: '2026-12-01T00:00:00Z',
              },
            ],
            selectedVersion: { id: 'ver-1' },
          }),
        } as Response;
      }
      if (url.endsWith('/resource-explosion?resourceType=MAT')) {
        return { ok: true, status: 200, json: async () => matOnlyExplosion } as Response;
      }
      if (url.endsWith('/resource-explosion')) {
        return { ok: true, status: 200, json: async () => allExplosion } as Response;
      }
      return { ok: true, status: 200, json: async () => ({}) } as Response;
    });

    render(<ResourceExplosionView />);

    await waitFor(() => {
      expect(screen.getByText('MAT-0001')).toBeInTheDocument();
      expect(screen.getByText('MO-0001')).toBeInTheDocument();
    });

    // Filter by MAT only
    fireEvent.click(screen.getByRole('button', { name: 'Materiales (MAT)' }));
    await waitFor(() => {
      expect(screen.getByText('MAT-0001')).toBeInTheDocument();
      expect(screen.queryByText('MO-0001')).not.toBeInTheDocument();
    });

    // Expand traceability
    fireEvent.click(screen.getByRole('button', { name: /Ver trazabilidad/i }));
    expect(screen.getByText('R01.01.001')).toBeInTheDocument();
  });

  it('abre comparativa Mejor Precio por Insumo y aplica cotización ganadora a versión en borrador', async () => {
    const onNotify = vi.fn();

    const suppliers = [
      {
        id: 'sup-1',
        legalName: 'Corralón Norte SA',
        taxId: '30-71111111-9',
        specialty: 'Materiales Gruesos',
        contactName: 'Juan',
        email: 'ventas@norte.test',
        phone: '11-4000-0001',
        notes: null,
        createdAtUtc: '2026-12-01T00:00:00Z',
        quotes: [
          {
            id: 'q-1',
            supplierId: 'sup-1',
            supplierName: 'Corralón Norte SA',
            resourceCode: 'MAT-0001',
            resourceName: 'Cemento Portland',
            unit: 'bol',
            currencyCode: 'ARS',
            unitPrice: 9500,
            quoteDate: '2026-12-10',
            validUntilDate: '2026-12-31',
            paymentTerms: 'Contado',
            notes: null,
            createdAtUtc: '2026-12-10T00:00:00Z',
          },
        ],
      },
    ];

    const comparisons = [
      {
        resourceCode: 'MAT-0001',
        resourceName: 'Cemento Portland',
        unit: 'bol',
        bestQuoteId: 'q-2',
        bestSupplierName: 'Distribuidora Sur SRL',
        bestCurrencyCode: 'ARS',
        bestUnitPrice: 8800,
        quotes: [
          {
            id: 'q-2',
            supplierId: 'sup-2',
            supplierName: 'Distribuidora Sur SRL',
            resourceCode: 'MAT-0001',
            resourceName: 'Cemento Portland',
            unit: 'bol',
            currencyCode: 'ARS',
            unitPrice: 8800,
            quoteDate: '2026-12-11',
            validUntilDate: '2026-12-31',
            paymentTerms: '30 días',
            notes: null,
            createdAtUtc: '2026-12-11T00:00:00Z',
          },
          suppliers[0].quotes[0],
        ],
      },
    ];

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url === '/api/suppliers') {
        return { ok: true, status: 200, json: async () => suppliers } as Response;
      }
      if (url === '/api/suppliers/comparisons') {
        return { ok: true, status: 200, json: async () => comparisons } as Response;
      }
      if (url === '/api/projects') {
        return {
          ok: true,
          status: 200,
          json: async () => [
            {
              id: 'prj-1',
              code: 'PRY-2026-001',
              name: 'Obra Compras',
              location: 'Tigre',
              coveredAreaM2: 200,
              semiCoveredAreaM2: 20,
              clientName: 'Cliente',
              activeVersionId: 'ver-1',
              activeVersionCode: 'v1',
              activeVersionType: 'BASE',
              activeVersionStatus: 'BORRADOR',
              baseCurrencyCode: 'ARS',
              secondaryCurrencyCode: 'USD',
              directTotal: 310000,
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
                directTotal: 310000,
                createdAtUtc: '2026-12-01T00:00:00Z',
              },
            ],
            selectedVersion: { id: 'ver-1' },
          }),
        } as Response;
      }
      if (url.endsWith('/apply-supplier-quote') && init?.method === 'POST') {
        return {
          ok: true,
          status: 200,
          json: async () => ({
            supplierQuoteId: 'q-2',
            supplierName: 'Distribuidora Sur SRL',
            resourceCode: 'MAT-0001',
            currencyCode: 'ARS',
            appliedUnitPrice: 8800,
            updatedApuLinesCount: 2,
            previousDirectTotal: 310000,
            newDirectTotal: 284800,
            updatedTree: {},
          }),
        } as Response;
      }
      return { ok: true, status: 200, json: async () => ({}) } as Response;
    });

    render(<SuppliersModule onNotify={onNotify} />);

    await waitFor(() => {
      expect(screen.getByText('Corralón Norte SA')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByRole('button', { name: /Mejor Precio por Insumo/i }));
    expect(
      screen.getByRole('dialog', { name: /Comparativa · Mejor Precio por Insumo/i }),
    ).toBeInTheDocument();
    expect(screen.getByText('MEJOR PRECIO')).toBeInTheDocument();

    const applyButtons = screen.getAllByRole('button', { name: 'Aplicar a borrador' });
    fireEvent.click(applyButtons[0]);

    await waitFor(() => {
      expect(onNotify).toHaveBeenCalledWith(
        'COT-APL',
        expect.stringContaining('Distribuidora Sur SRL'),
      );
    });
  });
});
