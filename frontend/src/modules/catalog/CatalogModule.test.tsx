import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { CatalogModule } from './CatalogModule';

describe('CatalogModule', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('navega por presets y tarjetas jerárquicas y abre el modal de importación JSON con dry-run', async () => {
    const onNotify = vi.fn();

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString();

      if (url.startsWith('/api/catalog/templates') && !url.includes('/tree')) {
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
              description: 'Preset tradicional',
              isSystemPreset: true,
              chapterCount: 1,
              itemCount: 1,
            },
            {
              id: 'tpl-madera',
              tenantId: null,
              scope: 'global',
              typology: 'MADERA',
              code: 'MADERA',
              name: 'Obra en Madera',
              description: 'Preset madera',
              isSystemPreset: true,
              chapterCount: 1,
              itemCount: 1,
            },
          ],
        } as Response;
      }

      if (url.includes('/tree')) {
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
            description: 'Preset tradicional',
            isSystemPreset: true,
            chapters: [
              {
                id: 'ch-1',
                templateId: 'tpl-humeda',
                tenantId: null,
                code: 'R01',
                name: 'Trabajos Preliminares',
                description: null,
                sortOrder: 1,
                subChapters: [
                  {
                    id: 'sub-1',
                    chapterId: 'ch-1',
                    tenantId: null,
                    code: 'R01.01',
                    name: 'Replanteo y Obrador',
                    description: null,
                    sortOrder: 1,
                    items: [
                      {
                        id: 'itm-1',
                        subChapterId: 'sub-1',
                        tenantId: null,
                        code: 'R01.01.001',
                        name: 'Limpieza de terreno y replanteo',
                        unit: 'm2',
                        technicalDescription: 'Replanteo planialtimétrico.',
                        sortOrder: 1,
                        laborTrade: 'LIMPIEZA_VARIOS',
                        crewComposition: '2 Ayudantes',
                        standardLaborHoursPerUnit: 0.25,
                        laborConditioningFactor: 1.0,
                        effectiveLaborHoursPerUnit: 0.25,
                        resources: [
                          {
                            id: 'ir-1',
                            catalogResourceId: 'res-1',
                            resourceCode: 'MAT-0001',
                            resourceType: 'Material',
                            resourceName: 'Cemento Portland 50 kg',
                            resourceUnit: 'bolsa',
                            currencyCode: 'ARS',
                            unitPrice: 11800,
                            yield: 0.25,
                            wastePercentage: 5,
                            directCost: 3097.5,
                          },
                        ],
                      },
                      {
                        id: 'itm-2',
                        subChapterId: 'sub-1',
                        tenantId: null,
                        code: 'R01.01.002',
                        name: 'Tablero provisorio de obra',
                        unit: 'u',
                        technicalDescription: 'Ítem estructural sin precio.',
                        sortOrder: 2,
                        laborTrade: 'ELECTRICIDAD',
                        crewComposition: '1 Oficial Electricista',
                        standardLaborHoursPerUnit: 4.0,
                        laborConditioningFactor: 1.1,
                        effectiveLaborHoursPerUnit: 4.4,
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

      if (url.startsWith('/api/catalog/resources')) {
        return {
          ok: true,
          status: 200,
          json: async () => [
            {
              id: 'res-1',
              tenantId: null,
              scope: 'global',
              code: 'MAT-0001',
              type: 'Material',
              name: 'Cemento Portland 50 kg',
              unit: 'bolsa',
              currencyCode: 'ARS',
              unitPrice: 11800,
              effectiveDate: '2026-12-01',
              updatedAtUtc: '2026-12-01T00:00:00Z',
            },
          ],
        } as Response;
      }

      if (url === '/api/catalog/import/json' && init?.method === 'POST') {
        return {
          ok: true,
          status: 200,
          json: async () => ({
            schemaVersion: '1.0',
            applied: false,
            createdCount: 0,
            updatedCount: 1,
            unchangedCount: 0,
            changes: [
              {
                entityType: 'Resource',
                code: 'MAT-0001',
                action: 'UPDATE',
                fieldSummary: 'ARS 11800.0000 -> ARS 13500.0000',
                oldUnitPrice: 11800,
                newUnitPrice: 13500,
              },
            ],
          }),
        } as Response;
      }

      return { ok: true, status: 200, json: async () => ({}) } as Response;
    });

    render(
      <CatalogModule
        canEditGlobal
        defaultWriteScope="global"
        onNotify={onNotify}
      />,
    );

    await waitFor(() => {
      expect(screen.getByText('Obra Húmeda / Tradicional', { selector: 'h2' })).toBeInTheDocument();
      expect(screen.getByText('Limpieza de terreno y replanteo')).toBeInTheDocument();
      expect(screen.getByText('Tablero provisorio de obra')).toBeInTheDocument();
      expect(screen.getByText('SIN PRECIO')).toBeInTheDocument();
      expect(screen.getByText(/4,40 hs\/u/i)).toBeInTheDocument();
      expect(screen.getByText('MAT-0001')).toBeInTheDocument();
    });

    // Filter by LaborTrade (ELECTRICIDAD)
    fireEvent.change(screen.getByLabelText('Filtrar por gremio'), {
      target: { value: 'ELECTRICIDAD' },
    });
    expect(screen.getByText('Tablero provisorio de obra')).toBeInTheDocument();
    expect(screen.queryByText('Limpieza de terreno y replanteo')).not.toBeInTheDocument();
    fireEvent.change(screen.getByLabelText('Filtrar por gremio'), { target: { value: '' } });

    // Open Import/Export modal and run Dry-Run preview
    fireEvent.click(screen.getByRole('button', { name: 'Importar / Exportar JSON-SQL' }));
    expect(
      screen.getByRole('dialog', {
        name: 'Importación / Exportación Determinista (JSON y SQL)',
      }),
    ).toBeInTheDocument();

    fireEvent.change(screen.getByLabelText('Documento JSON v1.0'), {
      target: {
        value: JSON.stringify({
          schemaVersion: '1.0',
          resources: [
            {
              code: 'MAT-0001',
              type: 'Material',
              name: 'Cemento Portland 50 kg',
              unit: 'bolsa',
              currencyCode: 'ARS',
              unitPrice: 13500,
              effectiveDate: '2026-12-12',
            },
          ],
          templates: [],
        }),
      },
    });

    fireEvent.click(screen.getByRole('button', { name: 'Vista previa (Dry-Run)' }));

    await waitFor(() => {
      expect(screen.getByLabelText('Vista previa de cambios')).toHaveTextContent('ACTUALIZADOS: 1');
      expect(screen.getByLabelText('Vista previa de cambios')).toHaveTextContent(
        'ARS 11800.0000 -> ARS 13500.0000',
      );
    });
  });
});
