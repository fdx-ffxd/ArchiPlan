import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { useState } from 'react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import type { CurrencyDisplayMode } from '../../types/budget';
import { CostsIndicesModule } from './CostsIndicesModule';

function Harness({ onNotify }: { onNotify: (code: string, message: string) => void }) {
  const [mode, setMode] = useState<CurrencyDisplayMode>('LOCAL');
  const [fxNonce, setFxNonce] = useState(0);
  const [idxNonce, setIdxNonce] = useState(0);
  const [wizNonce, setWizNonce] = useState(0);
  return (
    <>
      <div>
        <button type="button" onClick={() => setFxNonce((n) => n + 1)}>
          Ribbon: Tipos de cambio
        </button>
        <button type="button" onClick={() => setIdxNonce((n) => n + 1)}>
          Ribbon: Índices IPC / ICC
        </button>
        <button type="button" onClick={() => setWizNonce((n) => n + 1)}>
          Ribbon: Reexpresar por IPC / ICC
        </button>
      </div>
      <CostsIndicesModule
        canWriteGlobal={false}
        defaultScope="tenant"
        currencyMode={mode}
        onCurrencyModeChange={setMode}
        openExchangeRateNonce={fxNonce}
        openPriceIndexNonce={idxNonce}
        openIndexationNonce={wizNonce}
        openTransferNonce={0}
        onNotify={onNotify}
      />
    </>
  );
}

describe('CostsIndicesModule (Bimonetario e Índices IPC/ICC)', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('conmuta Moneda Local / Extranjera / Vista Dual mostrando TC fechado y opera modales de TC e Indexación ICC', async () => {
    const onNotify = vi.fn();

    const tree = {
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
      appliedExchangeRateSourceNote: 'MEP Diciembre',
      materialsDirectTotal: 600000,
      laborDirectTotal: 240000,
      equipmentDirectTotal: 0,
      subcontractDirectTotal: 0,
      projectDirectTotal: 840000,
      totalPrimaryCurrency: 840000,
      totalSecondaryCurrency: 700,
      materialsDirectTotalSecondary: 500,
      laborDirectTotalSecondary: 200,
      equipmentDirectTotalSecondary: 0,
      subcontractDirectTotalSecondary: 0,
      chapters: [],
    };

    const rates = [
      {
        id: 'fx-1',
        scope: 'GLOBAL',
        baseCurrency: 'ARS',
        quoteCurrency: 'USD',
        effectiveDate: '2026-12-01',
        rate: 1200,
        rateType: 'MEP',
        sourceNote: 'MEP Diciembre',
        createdAtUtc: '2026-12-01T10:00:00Z',
      },
    ];

    const indices = [
      {
        id: 'icc-1',
        scope: 'GLOBAL',
        indexType: 'ICC',
        periodYear: 2026,
        periodMonth: 7,
        periodCode: '2026-07',
        indexValue: 100,
        monthlyVariationPercent: 2.5,
        source: 'CAC',
        createdAtUtc: '2026-07-01T00:00:00Z',
      },
      {
        id: 'icc-2',
        scope: 'GLOBAL',
        indexType: 'ICC',
        periodYear: 2026,
        periodMonth: 12,
        periodCode: '2026-12',
        indexValue: 115,
        monthlyVariationPercent: 3,
        source: 'CAC',
        createdAtUtc: '2026-12-01T00:00:00Z',
      },
    ];

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString();

      if (url === '/api/economics/exchange-rates') {
        return { ok: true, status: 200, json: async () => rates } as Response;
      }
      if (url === '/api/economics/indices') {
        return { ok: true, status: 200, json: async () => indices } as Response;
      }
      if (url === '/api/projects') {
        return {
          ok: true,
          status: 200,
          json: async () => [
            {
              id: 'prj-1',
              code: 'PRY-2026-001',
              name: 'Casa Bimonetaria',
              location: 'Nordelta',
              coveredAreaM2: 200,
              semiCoveredAreaM2: 30,
              clientName: 'Cliente Demo',
              activeVersionId: 'ver-1',
              activeVersionCode: 'v1',
              activeVersionType: 'BASE',
              activeVersionStatus: 'BORRADOR',
              baseCurrencyCode: 'ARS',
              secondaryCurrencyCode: 'USD',
              directTotal: 840000,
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
                directTotal: 840000,
                createdAtUtc: '2026-12-01T00:00:00Z',
              },
            ],
            selectedVersion: { id: 'ver-1' },
          }),
        } as Response;
      }
      if (url === '/api/projects/prj-1/versions/ver-1/tree') {
        return { ok: true, status: 200, json: async () => tree } as Response;
      }
      if (url === '/api/projects/prj-1/versions/ver-1/indexation' && init?.method === 'POST') {
        const body = JSON.parse(String(init.body)) as { dryRun: boolean };
        return {
          ok: true,
          status: 200,
          json: async () => ({
            indexType: 'ICC',
            basePeriodCode: '2026-07',
            baseIndexValue: 100,
            targetPeriodCode: '2026-12',
            targetIndexValue: 115,
            factor: 1.15,
            targetScope: 'ALL_LOCAL',
            applied: !body.dryRun,
            affectedResourcesCount: 1,
            skippedResourcesCount: 1,
            baseCurrencyCode: 'ARS',
            secondaryCurrencyCode: 'USD',
            oldDirectTotalPrimary: 840000,
            newDirectTotalPrimary: 876000,
            oldDirectTotalSecondary: 700,
            newDirectTotalSecondary: 730,
            deltaPrimary: 36000,
            deltaPercent: 4.2857,
            changes: [
              {
                itemId: 'itm-1',
                itemCode: 'R01.01.001',
                resourceId: 'res-1',
                resourceCode: 'MO-0001',
                resourceType: 'Labor',
                resourceName: 'Oficial',
                currencyCode: 'ARS',
                oldUnitPrice: 24000,
                newUnitPrice: 27600,
                priceDelta: 3600,
              },
            ],
          }),
        } as Response;
      }

      return { ok: true, status: 200, json: async () => ({}) } as Response;
    });

    render(<Harness onNotify={onNotify} />);

    // Verify fixed dated Exchange Rate is displayed
    await waitFor(() => {
      expect(screen.getAllByText(/Fecha: 2026-12-01/i).length).toBeGreaterThan(0);
      expect(screen.getByText(/Consolidado ARS/i)).toBeInTheDocument();
    });

    // Switch to Moneda Extranjera (USD)
    fireEvent.click(screen.getByRole('button', { name: /Moneda Extranjera \(USD\)/i }));
    expect(screen.getByText(/Consolidado USD/i)).toBeInTheDocument();
    expect(screen.queryByText(/Consolidado ARS/i)).not.toBeInTheDocument();

    // Switch to Vista Dual (both ARS and USD cards visible)
    fireEvent.click(screen.getByRole('button', { name: 'Vista Dual' }));
    expect(screen.getByText(/Consolidado ARS/i)).toBeInTheDocument();
    expect(screen.getByText(/Consolidado USD/i)).toBeInTheDocument();

    // Open Gestión de Tipos de Cambio modal via Ribbon command
    fireEvent.click(screen.getByRole('button', { name: 'Ribbon: Tipos de cambio' }));
    expect(screen.getByRole('dialog', { name: /Gestión de Tipos de Cambio/i })).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Cerrar' }));

    // Open Índices IPC / ICC modal via Ribbon command
    fireEvent.click(screen.getByRole('button', { name: 'Ribbon: Índices IPC / ICC' }));
    expect(screen.getByRole('dialog', { name: /Índices IPC \/ ICC/i })).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Cerrar' }));

    // Open Indexation Wizard modal via Ribbon command, run Dry-Run, then Confirm & Apply
    fireEvent.click(screen.getByRole('button', { name: 'Ribbon: Reexpresar por IPC / ICC' }));
    expect(
      screen.getByRole('dialog', { name: /Reexpresar \/ Actualizar Presupuesto por IPC o ICC/i }),
    ).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /Simular impacto/i }));
    await waitFor(() => {
      expect(screen.getByText('1,150000')).toBeInTheDocument();
      expect(screen.getByText(/MO-0001/i)).toBeInTheDocument();
    });

    fireEvent.click(screen.getByRole('button', { name: 'Confirmar y Aplicar' }));
    await waitFor(() => {
      expect(onNotify).toHaveBeenCalledWith(
        'IDX-UPD',
        expect.stringContaining('factor 1,150000'),
      );
    });
  });
});
