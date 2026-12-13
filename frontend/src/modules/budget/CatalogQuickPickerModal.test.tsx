import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { CatalogQuickPickerModal } from './CatalogQuickPickerModal';

describe('CatalogQuickPickerModal', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('permite cambiar entre tipologías (HUMEDA, METAL, PAISAJISMO), filtrar por gremio/búsqueda, seleccionar rubro completo e ítem con cantidad inicial y llamar a import-from-catalog', async () => {
    const onClose = vi.fn();
    const onImported = vi.fn();
    let capturedPayload: unknown = null;

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString();

      if (url === '/api/catalog/templates') {
        return {
          ok: true,
          status: 200,
          json: async () => [
            {
              id: 'tpl-humeda',
              tenantId: null,
              scope: 'global',
              typology: 'HUMEDA',
              code: 'HUMEDA',
              name: 'Obra Húmeda / Tradicional',
              description: 'Húmeda',
              isSystemPreset: true,
              chapterCount: 21,
              itemCount: 170,
            },
            {
              id: 'tpl-metal',
              tenantId: null,
              scope: 'global',
              typology: 'METAL',
              code: 'METAL',
              name: 'Obra Metálica / Steel Framing',
              description: 'Metal',
              isSystemPreset: true,
              chapterCount: 14,
              itemCount: 69,
            },
            {
              id: 'tpl-paisajismo',
              tenantId: null,
              scope: 'global',
              typology: 'PAISAJISMO',
              code: 'PAISAJISMO',
              name: 'Paisajismo y Exteriores',
              description: 'Paisajismo',
              isSystemPreset: true,
              chapterCount: 11,
              itemCount: 53,
            },
          ],
        } as Response;
      }

      if (url === '/api/catalog/templates/tpl-humeda/tree') {
        return {
          ok: true,
          status: 200,
          json: async () => ({
            id: 'tpl-humeda',
            tenantId: null,
            scope: 'global',
            typology: 'HUMEDA',
            code: 'HUMEDA',
            name: 'Obra Húmeda / Tradicional',
            description: 'Húmeda',
            isSystemPreset: true,
            chapters: [
              {
                id: 'ch-h1',
                templateId: 'tpl-humeda',
                tenantId: null,
                code: 'R01',
                name: 'TRABAJOS PRELIMINARES',
                description: null,
                sortOrder: 1,
                subChapters: [
                  {
                    id: 'sub-h1',
                    chapterId: 'ch-h1',
                    tenantId: null,
                    code: 'R01.01',
                    name: 'Preliminares y Replanteo',
                    description: null,
                    sortOrder: 1,
                    items: [
                      {
                        id: 'itm-h1',
                        subChapterId: 'sub-h1',
                        tenantId: null,
                        code: 'R01.01.001',
                        name: 'Limpieza terreno / obra',
                        unit: 'm2',
                        technicalDescription: '',
                        sortOrder: 1,
                        laborTrade: 'LIMPIEZA_VARIOS',
                        crewComposition: '2 Ayudantes',
                        standardLaborHoursPerUnit: 0.15,
                        laborConditioningFactor: 1.0,
                        effectiveLaborHoursPerUnit: 0.15,
                        resources: [],
                      },
                      {
                        id: 'itm-h2',
                        subChapterId: 'sub-h1',
                        tenantId: null,
                        code: 'R01.01.002',
                        name: 'Obrador y servicios',
                        unit: 'm2',
                        technicalDescription: '',
                        sortOrder: 2,
                        laborTrade: 'ALBANILERIA',
                        crewComposition: '1 Oficial + 1 Ayudante',
                        standardLaborHoursPerUnit: 3.5,
                        laborConditioningFactor: 1.0,
                        effectiveLaborHoursPerUnit: 3.5,
                        resources: [],
                      },
                    ],
                  },
                ],
              },
            ],
          }),
        } as Response;
      }

      if (url === '/api/catalog/templates/tpl-metal/tree') {
        return {
          ok: true,
          status: 200,
          json: async () => ({
            id: 'tpl-metal',
            tenantId: null,
            scope: 'global',
            typology: 'METAL',
            code: 'METAL',
            name: 'Obra Metálica / Steel Framing',
            description: 'Metal',
            isSystemPreset: true,
            chapters: [
              {
                id: 'ch-m1',
                templateId: 'tpl-metal',
                tenantId: null,
                code: 'R04',
                name: 'PANELIZADO STEEL FRAMING',
                description: null,
                sortOrder: 4,
                subChapters: [
                  {
                    id: 'sub-m1',
                    chapterId: 'ch-m1',
                    tenantId: null,
                    code: 'R04.01',
                    name: 'Muros Portantes PGC',
                    description: null,
                    sortOrder: 1,
                    items: [
                      {
                        id: 'itm-m1',
                        subChapterId: 'sub-m1',
                        tenantId: null,
                        code: 'R04.01.001',
                        name: 'Panel portante PGC 100 e=1.25 mm',
                        unit: 'm2',
                        technicalDescription: '',
                        sortOrder: 1,
                        laborTrade: 'STEEL_FRAMING',
                        crewComposition: '1 Oficial Montador + 1 Ayudante',
                        standardLaborHoursPerUnit: 1.1,
                        laborConditioningFactor: 1.05,
                        effectiveLaborHoursPerUnit: 1.155,
                        resources: [],
                      },
                      {
                        id: 'itm-m2',
                        subChapterId: 'sub-m1',
                        tenantId: null,
                        code: 'R04.01.002',
                        name: 'Pintura anticorrosiva epoxi',
                        unit: 'm2',
                        technicalDescription: '',
                        sortOrder: 2,
                        laborTrade: 'PINTURA',
                        crewComposition: '1 Oficial Pintor',
                        standardLaborHoursPerUnit: 0.7,
                        laborConditioningFactor: 1.0,
                        effectiveLaborHoursPerUnit: 0.7,
                        resources: [],
                      },
                    ],
                  },
                ],
              },
            ],
          }),
        } as Response;
      }

      if (url === '/api/catalog/templates/tpl-paisajismo/tree') {
        return {
          ok: true,
          status: 200,
          json: async () => ({
            id: 'tpl-paisajismo',
            tenantId: null,
            scope: 'global',
            typology: 'PAISAJISMO',
            code: 'PAISAJISMO',
            name: 'Paisajismo y Exteriores',
            description: 'Paisajismo',
            isSystemPreset: true,
            chapters: [
              {
                id: 'ch-p1',
                templateId: 'tpl-paisajismo',
                tenantId: null,
                code: 'R04',
                name: 'SISTEMA DE RIEGO AUTOMATIZADO',
                description: null,
                sortOrder: 4,
                subChapters: [
                  {
                    id: 'sub-p1',
                    chapterId: 'ch-p1',
                    tenantId: null,
                    code: 'R04.01',
                    name: 'Red de Riego',
                    description: null,
                    sortOrder: 1,
                    items: [
                      {
                        id: 'itm-p1',
                        subChapterId: 'sub-p1',
                        tenantId: null,
                        code: 'R04.01.001',
                        name: 'Tendido cañería riego PEBD 32 mm',
                        unit: 'm',
                        technicalDescription: '',
                        sortOrder: 1,
                        laborTrade: 'RIEGO_AUTOMATIZADO',
                        crewComposition: '1 Oficial Riego + 1 Ayudante',
                        standardLaborHoursPerUnit: 0.45,
                        laborConditioningFactor: 1.0,
                        effectiveLaborHoursPerUnit: 0.45,
                        resources: [],
                      },
                    ],
                  },
                ],
              },
            ],
          }),
        } as Response;
      }

      if (
        url === '/api/projects/prj-1/versions/ver-1/import-from-catalog' &&
        init?.method === 'POST'
      ) {
        capturedPayload = JSON.parse(String(init.body));
        return {
          ok: true,
          status: 200,
          json: async () => ({
            importedChaptersCount: 2,
            importedSubChaptersCount: 2,
            importedItemsCount: 3,
            importedResourcesCount: 0,
            reusedChaptersCount: 0,
            reusedSubChaptersCount: 0,
            totalDirectPrimary: 0,
            totalIndirectPrimary: 0,
            totalFeesAndContributionsPrimary: 0,
            grandTotalPrimary: 0,
            tree: {
              budgetVersionId: 'ver-1',
              projectId: 'prj-1',
              versionCode: 'v1',
              type: 'BASE',
              status: 'BORRADOR',
              baseCurrencyCode: 'ARS',
              secondaryCurrencyCode: 'USD',
              displayCurrencyCode: 'ARS',
              exchangeRateId: null,
              appliedExchangeRateValue: 1200,
              appliedExchangeRateDate: '2026-10-01',
              appliedExchangeRateType: 'MEP',
              appliedExchangeRateSourceNote: null,
              materialsDirectTotal: 0,
              laborDirectTotal: 0,
              equipmentDirectTotal: 0,
              subcontractDirectTotal: 0,
              projectDirectTotal: 0,
              totalPrimaryCurrency: 0,
              totalSecondaryCurrency: 0,
              materialsDirectTotalSecondary: 0,
              laborDirectTotalSecondary: 0,
              equipmentDirectTotalSecondary: 0,
              subcontractDirectTotalSecondary: 0,
              chapters: [],
            },
          }),
        } as Response;
      }

      return { ok: true, status: 200, json: async () => ({}) } as Response;
    });

    render(
      <CatalogQuickPickerModal
        projectId="prj-1"
        versionId="ver-1"
        versionCode="v1"
        onClose={onClose}
        onImported={onImported}
      />,
    );

    // 1. Default HUMEDA loads and allows selecting entire chapter R01
    await waitFor(() => {
      expect(screen.getByText('Limpieza terreno / obra')).toBeInTheDocument();
      expect(screen.getByText('Obrador y servicios')).toBeInTheDocument();
    });

    fireEvent.click(screen.getByLabelText('Seleccionar rubro R01 TRABAJOS PRELIMINARES'));
    expect(screen.getByText('2 ítems seleccionados')).toBeInTheDocument();

    // 2. Switch to METAL and filter by trade STEEL_FRAMING + search
    fireEvent.change(screen.getByLabelText('Tipología constructiva'), {
      target: { value: 'tpl-metal' },
    });

    await waitFor(() => {
      expect(screen.getByText('Panel portante PGC 100 e=1.25 mm')).toBeInTheDocument();
      expect(screen.getByText('Pintura anticorrosiva epoxi')).toBeInTheDocument();
    });

    fireEvent.change(screen.getByLabelText('Gremio / Especialidad'), {
      target: { value: 'STEEL_FRAMING' },
    });
    expect(screen.getByText('Panel portante PGC 100 e=1.25 mm')).toBeInTheDocument();
    expect(screen.queryByText('Pintura anticorrosiva epoxi')).not.toBeInTheDocument();

    fireEvent.change(screen.getByLabelText('Buscar código o descripción'), {
      target: { value: 'PGC 100' },
    });
    expect(screen.getByText('Panel portante PGC 100 e=1.25 mm')).toBeInTheDocument();

    // Clear filters and switch to PAISAJISMO to select 1 item with initial quantity 45.5
    fireEvent.change(screen.getByLabelText('Gremio / Especialidad'), { target: { value: '' } });
    fireEvent.change(screen.getByLabelText('Buscar código o descripción'), {
      target: { value: '' },
    });
    fireEvent.change(screen.getByLabelText('Tipología constructiva'), {
      target: { value: 'tpl-paisajismo' },
    });

    await waitFor(() => {
      expect(screen.getByText('Tendido cañería riego PEBD 32 mm')).toBeInTheDocument();
    });

    fireEvent.change(screen.getByLabelText('Cantidad inicial R04.01.001'), {
      target: { value: '45.5000' },
    });
    expect(screen.getByText('3 ítems seleccionados')).toBeInTheDocument();

    // 3. Submit import
    fireEvent.click(screen.getByRole('button', { name: 'Agregar al presupuesto' }));

    await waitFor(() => {
      expect(onImported).toHaveBeenCalledTimes(1);
    });

    expect(capturedPayload).toEqual({
      chapterIds: ['ch-h1', 'ch-p1'],
      items: [{ catalogItemId: 'itm-p1', initialQuantity: 45.5 }],
    });
  });
});
