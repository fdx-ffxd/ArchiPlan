import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { BudgetModule } from './BudgetModule';

describe('BudgetModule & ApuEditorModal', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('renderiza tarjetas jerárquicas calculadas y permite abrir el modal APU agregando un insumo manual', async () => {
    const onNotify = vi.fn();

    const initialTree = {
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
      materialsDirectTotal: 2200,
      laborDirectTotal: 3000,
      equipmentDirectTotal: 0,
      subcontractDirectTotal: 0,
      projectDirectTotal: 5200,
      totalPrimaryCurrency: 5200,
      totalSecondaryCurrency: 4.3333,
      materialsDirectTotalSecondary: 1.8333,
      laborDirectTotalSecondary: 2.5,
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
          chapterDirectTotal: 5200,
          chapterDirectTotalSecondary: 4.3333,
          incidencePercent: 100,
          subChapters: [
            {
              id: 'sub-1',
              chapterId: 'ch-1',
              code: 'R01.01',
              name: 'Muros Portantes',
              description: null,
              sortOrder: 1,
              subChapterDirectTotal: 5200,
              subChapterDirectTotalSecondary: 4.3333,
              incidencePercent: 100,
              items: [
                {
                  id: 'itm-1',
                  subChapterId: 'sub-1',
                  sourceCatalogItemId: null,
                  code: 'R01.01.001',
                  name: 'Muro cerámico 18 cm',
                  unit: 'm2',
                  takeoffQuantity: 10,
                  technicalDescription: 'Mortero reforzado',
                  sortOrder: 1,
                  laborTrade: 'ALBANILERIA',
                  crewComposition: '1 Oficial + 1 Ayudante',
                  standardLaborHoursPerUnit: 1.5,
                  laborConditioningFactor: 1.2,
                  effectiveLaborHoursPerUnit: 1.8,
                  laborConditioningNotes: 'Trabajo en altura',
                  requiredEquipmentNotes: 'Andamio tubular',
                  materialsUnitCost: 220,
                  laborUnitCost: 300,
                  equipmentUnitCost: 0,
                  subcontractUnitCost: 0,
                  itemDirectUnitCost: 520,
                  itemDirectUnitCostSecondary: 0.4333,
                  itemDirectTotal: 5200,
                  itemDirectTotalSecondary: 4.3333,
                  incidencePercent: 100,
                  lines: [
                    {
                      id: 'line-1',
                      sourceCatalogResourceId: null,
                      resourceCode: 'MAT-0001',
                      resourceType: 'Material',
                      resourceName: 'Ladrillo cerámico 18',
                      unit: 'u',
                      currencyCode: 'ARS',
                      nativeUnitPrice: 100,
                      unitPriceInBaseCurrency: 100,
                      unitPriceInSecondaryCurrency: 0.0833,
                      consumptionPerUnit: 2,
                      theoreticalWastePercent: 10,
                      effectiveQuantity: 2.2,
                      lineDirectCost: 220,
                      lineDirectCostSecondary: 0.1833,
                    },
                    {
                      id: 'line-2',
                      sourceCatalogResourceId: null,
                      resourceCode: 'MO-0001',
                      resourceType: 'Labor',
                      resourceName: 'Oficial albañil',
                      unit: 'hh',
                      currencyCode: 'ARS',
                      nativeUnitPrice: 200,
                      unitPriceInBaseCurrency: 200,
                      unitPriceInSecondaryCurrency: 0.1667,
                      consumptionPerUnit: 1.5,
                      theoreticalWastePercent: 0,
                      effectiveQuantity: 1.5,
                      lineDirectCost: 300,
                      lineDirectCostSecondary: 0.25,
                    },
                  ],
                },
                {
                  id: 'itm-2',
                  subChapterId: 'sub-1',
                  sourceCatalogItemId: 'cat-2',
                  code: 'R01.01.002',
                  name: 'Encadenado superior estructural',
                  unit: 'm',
                  takeoffQuantity: 20,
                  technicalDescription: '',
                  sortOrder: 2,
                  laborTrade: 'HORMIGON_ARMADO',
                  crewComposition: '1 Oficial Armador + 1 Ayudante',
                  standardLaborHoursPerUnit: 1.2,
                  laborConditioningFactor: 1.0,
                  effectiveLaborHoursPerUnit: 1.2,
                  materialsUnitCost: 0,
                  laborUnitCost: 0,
                  equipmentUnitCost: 0,
                  subcontractUnitCost: 0,
                  itemDirectUnitCost: 0,
                  itemDirectUnitCostSecondary: 0,
                  itemDirectTotal: 0,
                  itemDirectTotalSecondary: 0,
                  incidencePercent: 0,
                  lines: [],
                },
              ],
            },
          ],
        },
      ],
    };

    const updatedTree = {
      ...initialTree,
      equipmentDirectTotal: 800,
      projectDirectTotal: 6000,
      totalPrimaryCurrency: 6000,
      totalSecondaryCurrency: 5,
      equipmentDirectTotalSecondary: 0.6667,
      chapters: [
        {
          ...initialTree.chapters[0],
          chapterDirectTotal: 6000,
          chapterDirectTotalSecondary: 5,
          subChapters: [
            {
              ...initialTree.chapters[0].subChapters[0],
              subChapterDirectTotal: 6000,
              subChapterDirectTotalSecondary: 5,
              items: [
                {
                  ...initialTree.chapters[0].subChapters[0].items[0],
                  equipmentUnitCost: 80,
                  itemDirectUnitCost: 600,
                  itemDirectUnitCostSecondary: 0.5,
                  itemDirectTotal: 6000,
                  itemDirectTotalSecondary: 5,
                  lines: [
                    ...initialTree.chapters[0].subChapters[0].items[0].lines,
                    {
                      id: 'line-3',
                      sourceCatalogResourceId: null,
                      resourceCode: 'EQ-0001',
                      resourceType: 'Equipment',
                      resourceName: 'Hormigonera',
                      unit: 'hm',
                      currencyCode: 'ARS',
                      nativeUnitPrice: 160,
                      unitPriceInBaseCurrency: 160,
                      unitPriceInSecondaryCurrency: 0.1333,
                      consumptionPerUnit: 0.5,
                      theoreticalWastePercent: 0,
                      effectiveQuantity: 0.5,
                      lineDirectCost: 80,
                      lineDirectCostSecondary: 0.0667,
                    },
                  ],
                },
              ],
            },
          ],
        },
      ],
    };

    let syncLaborCalled = false;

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
              name: 'Casa Patio Norte',
              location: 'San Isidro',
              coveredAreaM2: 150,
              semiCoveredAreaM2: 20,
              clientName: 'Familia López',
              activeVersionId: 'ver-1',
              activeVersionCode: 'v1',
              activeVersionType: 'BASE',
              activeVersionStatus: 'BORRADOR',
              baseCurrencyCode: 'ARS',
              secondaryCurrencyCode: 'USD',
              directTotal: 5200,
              versionCount: 1,
              createdAtUtc: '2026-12-12T10:00:00Z',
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
                directTotal: 5200,
                createdAtUtc: '2026-12-12T10:00:00Z',
              },
            ],
            selectedVersion: { id: 'ver-1' },
          }),
        } as Response;
      }

      if (url === '/api/projects/prj-1/versions/ver-1/tree') {
        return { ok: true, status: 200, json: async () => initialTree } as Response;
      }

      if (url.startsWith('/api/catalog/resources')) {
        return { ok: true, status: 200, json: async () => [] } as Response;
      }

      if (
        url === '/api/projects/prj-1/versions/ver-1/items/itm-1' &&
        init?.method === 'PUT'
      ) {
        return { ok: true, status: 200, json: async () => updatedTree } as Response;
      }

      if (
        url === '/api/projects/prj-1/versions/ver-1/items/itm-1/sync-labor-hours' &&
        init?.method === 'POST'
      ) {
        syncLaborCalled = true;
        return { ok: true, status: 200, json: async () => updatedTree } as Response;
      }

      if (
        url === '/api/projects/prj-1/versions/ver-1/items/itm-1/resources' &&
        init?.method === 'POST'
      ) {
        return { ok: true, status: 201, json: async () => updatedTree } as Response;
      }

      return { ok: true, status: 200, json: async () => ({}) } as Response;
    });

    render(<BudgetModule onNotify={onNotify} />);

    await waitFor(() => {
      expect(screen.getByText('Muro cerámico 18 cm')).toBeInTheDocument();
      expect(screen.getByText('Encadenado superior estructural')).toBeInTheDocument();
      expect(screen.getByText('SIN PRECIO')).toBeInTheDocument();
      expect(screen.getByText('INC 100,00%')).toBeInTheDocument();
      expect(screen.getByRole('button', { name: 'Agregar desde catálogo' })).toBeInTheDocument();
    });

    // Open APU Modal
    fireEvent.click(screen.getByRole('button', { name: 'APU (2)' }));
    expect(
      screen.getByRole('dialog', {
        name: /Análisis de Precios Unitarios \(APU\) · Muro cerámico 18 cm/i,
      }),
    ).toBeInTheDocument();
    expect(screen.getByText('Condicionantes de Mano de Obra y Equipos')).toBeInTheDocument();
    expect(screen.getByText(/MAT · Materiales \(1\)/i)).toBeInTheDocument();
    expect(screen.getByText(/MO · Mano de Obra \(1\)/i)).toBeInTheDocument();

    // Apply labor conditioning performance to MO line
    fireEvent.click(screen.getByRole('button', { name: 'Aplicar rendimiento a MO' }));
    await waitFor(() => {
      expect(syncLaborCalled).toBe(true);
    });

    // Switch to manual entry and add an equipment line
    fireEvent.click(screen.getByRole('button', { name: 'Carga manual puntual' }));
    fireEvent.change(screen.getByLabelText('Tipo de insumo'), { target: { value: 'Equipment' } });
    fireEvent.change(screen.getByLabelText(/Descripción del insumo/i), {
      target: { value: 'Hormigonera' },
    });
    fireEvent.change(screen.getByLabelText(/Unidad/i), { target: { value: 'hm' } });
    fireEvent.change(screen.getByLabelText('Rendimiento'), { target: { value: '0.500000' } });
    fireEvent.change(screen.getByLabelText('Desperdicio (%)'), { target: { value: '0.0000' } });
    fireEvent.change(screen.getByLabelText('Precio unitario'), { target: { value: '160.0000' } });

    fireEvent.click(screen.getByRole('button', { name: 'Agregar al APU' }));

    await waitFor(() => {
      expect(screen.getByText(/EQ · Equipos y Herramientas \(1\)/i)).toBeInTheDocument();
      expect(screen.getByLabelText('Resumen APU confirmado por servidor')).toHaveTextContent(
        'ARS 600,0000',
      );
    });
  });
});
