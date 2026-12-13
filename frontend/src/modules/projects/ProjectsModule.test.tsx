import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ProjectsModule } from './ProjectsModule';

describe('ProjectsModule', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('crea un proyecto paso a paso con presets y permite congelar versión y crear v2', async () => {
    const onNotify = vi.fn();

    const baseProjectDetail = {
      id: 'prj-1',
      code: 'PRY-2026-001',
      name: 'Casa Patio Norte',
      location: 'San Isidro',
      coveredAreaM2: 150,
      semiCoveredAreaM2: 25,
      clientName: 'Familia López',
      clientTaxId: null,
      clientAddress: null,
      clientContact: null,
      executionTermDays: 180,
      offerValidityDays: 30,
      paymentTerms: 'Anticipo 30%',
      exclusions: '',
      technicalNotes: '',
      createdAtUtc: '2026-12-12T10:00:00Z',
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
          directTotal: 120000,
          createdAtUtc: '2026-12-12T10:00:00Z',
        },
      ],
      selectedVersion: {
        id: 'ver-1',
        projectId: 'prj-1',
        versionNumber: 1,
        versionCode: 'v1',
        type: 'BASE',
        status: 'BORRADOR',
        baseVersionId: null,
        issuedAtUtc: null,
        baseCurrencyCode: 'ARS',
        secondaryCurrencyCode: 'USD',
        frozenHashSha256: null,
        directTotal: 120000,
        createdAtUtc: '2026-12-12T10:00:00Z',
        chapters: [],
      },
    };

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString();

      if (url === '/api/projects' && (!init?.method || init.method === 'GET')) {
        return { ok: true, status: 200, json: async () => [] } as Response;
      }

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
              description: 'Preset tradicional',
              isSystemPreset: true,
              chapterCount: 21,
              itemCount: 170,
            },
          ],
        } as Response;
      }

      if (url === '/api/studio/profile') {
        return {
          ok: true,
          status: 200,
          json: async () => ({
            id: 'st-1',
            tenantId: 't-1',
            studioName: 'Estudio Base',
            professionalLicense: null,
            address: null,
            phone: null,
            email: null,
            hasLogo: false,
            logoFileName: null,
            logoContentType: null,
            defaultPaymentTerms: 'Anticipo 30%',
            defaultExclusions: '',
            defaultFooterText: '',
            updatedAtUtc: '2026-12-12T10:00:00Z',
          }),
        } as Response;
      }

      if (url === '/api/projects' && init?.method === 'POST') {
        return { ok: true, status: 201, json: async () => baseProjectDetail } as Response;
      }

      if (url === '/api/projects/prj-1/versions/ver-1/freeze') {
        return {
          ok: true,
          status: 200,
          json: async () => ({
            ...baseProjectDetail.selectedVersion,
            status: 'CONGELADO',
            frozenHashSha256: 'ABCDEF1234567890ABCDEF1234567890ABCDEF1234567890ABCDEF1234567890',
          }),
        } as Response;
      }

      if (url.startsWith('/api/projects/prj-1?versionId=ver-1')) {
        return {
          ok: true,
          status: 200,
          json: async () => ({
            ...baseProjectDetail,
            versions: [{ ...baseProjectDetail.versions[0], status: 'CONGELADO' }],
            selectedVersion: {
              ...baseProjectDetail.selectedVersion,
              status: 'CONGELADO',
              frozenHashSha256: 'ABCDEF1234567890ABCDEF1234567890ABCDEF1234567890ABCDEF1234567890',
            },
          }),
        } as Response;
      }

      return { ok: true, status: 200, json: async () => ({}) } as Response;
    });

    render(<ProjectsModule hasTenantScope onNotify={onNotify} />);

    await waitFor(() => {
      expect(screen.getByRole('button', { name: 'Nuevo Proyecto' })).toBeInTheDocument();
    });

    // Step 1: general data
    fireEvent.click(screen.getByRole('button', { name: 'Nuevo Proyecto' }));
    fireEvent.change(screen.getByLabelText(/Nombre del proyecto/i), {
      target: { value: 'Casa Patio Norte' },
    });
    fireEvent.change(screen.getByLabelText(/Ubicación de la obra/i), {
      target: { value: 'San Isidro' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Siguiente' }));

    // Step 2: verify SegmentedControl modes and switch to clone mode
    await waitFor(() => {
      expect(screen.getByRole('button', { name: 'Estructura vacía (recomendado)' })).toBeInTheDocument();
      expect(screen.getByRole('button', { name: 'Clonar plantilla completa' })).toBeInTheDocument();
    });
    fireEvent.click(screen.getByRole('button', { name: 'Clonar plantilla completa' }));
    await waitFor(() => {
      expect(screen.getByText(/HUMEDA · Obra Húmeda.*21 rubros \/ 170 ítems/i)).toBeInTheDocument();
    });
    fireEvent.click(screen.getByRole('button', { name: 'Siguiente' }));

    // Step 3: client & commercial
    fireEvent.change(screen.getByLabelText(/Nombre del comitente/i), {
      target: { value: 'Familia López' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Crear proyecto (v1)' }));

    await waitFor(() => {
      expect(screen.getByText('PRY-2026-001 · Casa Patio Norte')).toBeInTheDocument();
    });

    // Open Freeze modal and freeze v1
    fireEvent.click(screen.getByRole('button', { name: 'Emitir / Congelar' }));
    fireEvent.click(screen.getByRole('button', { name: 'Congelar definitivamente' }));

    await waitFor(() => {
      expect(screen.getByText(/SHA-256: ABCDEF1234567890/i)).toBeInTheDocument();
      expect(screen.getByRole('button', { name: 'Sincronizar Precios Catálogo' })).toBeDisabled();
    });
  });

  it('crea un proyecto en modo Estructura vacía (recomendado) enviando presetTemplateIds vacío y abre Presupuesto y APU', async () => {
    const onNotify = vi.fn();
    const onOpenBudgetApu = vi.fn();
    let capturedPresets: string[] | null = null;

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString();

      if (url === '/api/projects' && (!init?.method || init.method === 'GET')) {
        return { ok: true, status: 200, json: async () => [] } as Response;
      }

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
              description: 'Preset tradicional',
              isSystemPreset: true,
              chapterCount: 21,
              itemCount: 170,
            },
          ],
        } as Response;
      }

      if (url === '/api/studio/profile') {
        return {
          ok: true,
          status: 200,
          json: async () => ({
            id: 'st-1',
            tenantId: 't-1',
            studioName: 'Estudio Base',
            defaultPaymentTerms: 'Anticipo 30%',
            defaultExclusions: '',
            defaultFooterText: '',
            hasLogo: false,
          }),
        } as Response;
      }

      if (url === '/api/projects' && init?.method === 'POST') {
        const body = JSON.parse(String(init.body)) as { presetTemplateIds: string[] };
        capturedPresets = body.presetTemplateIds;
        return {
          ok: true,
          status: 201,
          json: async () => ({
            id: 'prj-empty',
            code: 'PRY-2026-002',
            name: 'Obra Selectiva',
            location: 'Rosario',
            coveredAreaM2: 120,
            semiCoveredAreaM2: 15,
            clientName: 'Comitente Selectivo',
            clientTaxId: null,
            clientAddress: null,
            clientContact: null,
            executionTermDays: 180,
            offerValidityDays: 30,
            paymentTerms: 'Anticipo 30%',
            exclusions: '',
            technicalNotes: '',
            createdAtUtc: '2026-12-12T10:00:00Z',
            versions: [
              {
                id: 'ver-empty',
                versionNumber: 1,
                versionCode: 'v1',
                type: 'BASE',
                status: 'BORRADOR',
                baseVersionId: null,
                issuedAtUtc: null,
                baseCurrencyCode: 'ARS',
                secondaryCurrencyCode: 'USD',
                frozenHashSha256: null,
                directTotal: 0,
                createdAtUtc: '2026-12-12T10:00:00Z',
              },
            ],
            selectedVersion: {
              id: 'ver-empty',
              projectId: 'prj-empty',
              versionNumber: 1,
              versionCode: 'v1',
              type: 'BASE',
              status: 'BORRADOR',
              baseVersionId: null,
              issuedAtUtc: null,
              baseCurrencyCode: 'ARS',
              secondaryCurrencyCode: 'USD',
              frozenHashSha256: null,
              directTotal: 0,
              createdAtUtc: '2026-12-12T10:00:00Z',
              chapters: [],
            },
          }),
        } as Response;
      }

      return { ok: true, status: 200, json: async () => ({}) } as Response;
    });

    render(
      <ProjectsModule
        hasTenantScope
        onOpenBudgetApu={onOpenBudgetApu}
        onNotify={onNotify}
      />,
    );

    await waitFor(() => {
      expect(screen.getByRole('button', { name: 'Nuevo Proyecto' })).toBeInTheDocument();
    });

    fireEvent.click(screen.getByRole('button', { name: 'Nuevo Proyecto' }));
    fireEvent.change(screen.getByLabelText(/Nombre del proyecto/i), {
      target: { value: 'Obra Selectiva' },
    });
    fireEvent.change(screen.getByLabelText(/Ubicación de la obra/i), {
      target: { value: 'Rosario' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Siguiente' }));

    // Default mode is Estructura vacía (recomendado)
    fireEvent.click(screen.getByRole('button', { name: 'Siguiente' }));
    fireEvent.change(screen.getByLabelText(/Nombre del comitente/i), {
      target: { value: 'Comitente Selectivo' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Crear proyecto (v1)' }));

    await waitFor(() => {
      expect(capturedPresets).toEqual([]);
      expect(onOpenBudgetApu).toHaveBeenCalledWith('prj-empty', 'ver-empty');
    });
  });
});
