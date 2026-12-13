import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRoutes } from '../App';
import { AuthProvider } from '../modules/auth/AuthContext';

function jsonResponse(body: unknown, status = 200): Response {
  return {
    ok: status >= 200 && status < 300,
    status,
    headers: new Headers({ 'content-type': 'application/json' }),
    json: async () => body,
    text: async () => JSON.stringify(body),
  } as Response;
}

function binaryResponse(contentType: string, fileName: string): Response {
  return {
    ok: true,
    status: 200,
    headers: new Headers({
      'content-type': contentType,
      'content-disposition': `attachment; filename="${fileName}"`,
    }),
    blob: async () => new Blob(['BINARY-PAYLOAD'], { type: contentType }),
  } as Response;
}

describe('E2E Frontend Full 9-Step Platform Journey', () => {
  beforeEach(() => {
    window.localStorage.clear();
    vi.stubGlobal('URL', {
      ...URL,
      createObjectURL: vi.fn(() => 'blob:mock-download'),
      revokeObjectURL: vi.fn(),
    });
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('cubre interactivamente los 9 pasos completos: Landing→Login→Admin, Presets HUMEDA+INTERIORISMO, APU+TC+ICC, Indirectos+Vista Cliente blindada, Congelamiento v1, Desviaciones, Certificado Triplicado, Gantt+Curva ICC y 4 Exportaciones', async () => {
    const expiresAt = new Date(Date.now() + 30 * 60_000).toISOString();
    const adminUser = {
      id: 'u-admin',
      email: 'admin@archiplan.local',
      fullName: 'Administrador Plataforma',
      role: 'Admin',
      tenantId: 't-1',
      tenantCode: 'EST-001',
      tenantName: 'Estudio Arquitectura E2E',
    };

    let projectCreated = false;
    let versionStatus: 'BORRADOR' | 'CONGELADO' = 'BORRADOR';
    let frozenHash: string | null = null;
    let createdPresetIds: string[] = [];
    const clientViewNetworkLog: string[] = [];
    let recordingClientViewNetwork = false;
    const exportedUrls: string[] = [];
    const curveQueries: string[] = [];

    const buildProjectSummary = () => ({
      id: 'prj-e2e',
      code: 'PRY-2026-001',
      name: 'Casa E2E Integral',
      location: 'Vicente López',
      coveredAreaM2: 240,
      semiCoveredAreaM2: 40,
      clientName: 'Comitente E2E',
      activeVersionId: 'ver-e2e',
      activeVersionCode: 'v1',
      activeVersionType: 'BASE',
      activeVersionStatus: versionStatus,
      baseCurrencyCode: 'ARS',
      secondaryCurrencyCode: 'USD',
      directTotal: 1000000,
      versionCount: 1,
      createdAtUtc: '2026-12-01T00:00:00Z',
    });

    const buildProjectDetail = () => ({
      ...buildProjectSummary(),
      clientTaxId: '30-70000000-1',
      clientAddress: 'Av. Libertador 1000',
      clientContact: 'comitente@e2e.ar',
      executionTermDays: 180,
      offerValidityDays: 30,
      paymentTerms: 'Mensual',
      exclusions: '',
      technicalNotes: '',
      versions: [
        {
          id: 'ver-e2e',
          versionNumber: 1,
          versionCode: 'v1',
          type: 'BASE',
          status: versionStatus,
          baseVersionId: null,
          issuedAtUtc: versionStatus === 'CONGELADO' ? '2026-12-02T00:00:00Z' : null,
          baseCurrencyCode: 'ARS',
          secondaryCurrencyCode: 'USD',
          frozenHashSha256: frozenHash,
          directTotal: 1000000,
          createdAtUtc: '2026-12-01T00:00:00Z',
        },
      ],
      selectedVersion: {
        id: 'ver-e2e',
        projectId: 'prj-e2e',
        versionNumber: 1,
        versionCode: 'v1',
        type: 'BASE',
        status: versionStatus,
        baseVersionId: null,
        issuedAtUtc: versionStatus === 'CONGELADO' ? '2026-12-02T00:00:00Z' : null,
        baseCurrencyCode: 'ARS',
        secondaryCurrencyCode: 'USD',
        frozenHashSha256: frozenHash,
        directTotal: 1000000,
        createdAtUtc: '2026-12-01T00:00:00Z',
        chapters: [],
      },
    });

    const buildTree = () => ({
      budgetVersionId: 'ver-e2e',
      projectId: 'prj-e2e',
      versionCode: 'v1',
      type: 'BASE',
      status: versionStatus,
      baseCurrencyCode: 'ARS',
      secondaryCurrencyCode: 'USD',
      displayCurrencyCode: 'ARS',
      exchangeRateId: 'fx-1',
      appliedExchangeRateValue: 1250,
      appliedExchangeRateDate: '2027-01-05',
      appliedExchangeRateType: 'MEP',
      appliedExchangeRateSourceNote: 'BCRA E2E',
      materialsDirectTotal: 600000,
      laborDirectTotal: 400000,
      equipmentDirectTotal: 0,
      subcontractDirectTotal: 0,
      projectDirectTotal: 1000000,
      totalPrimaryCurrency: 1000000,
      totalSecondaryCurrency: 800,
      materialsDirectTotalSecondary: 480,
      laborDirectTotalSecondary: 320,
      equipmentDirectTotalSecondary: 0,
      subcontractDirectTotalSecondary: 0,
      chapters: [
        {
          id: 'ch-1',
          budgetVersionId: 'ver-e2e',
          code: 'R01',
          name: 'Estructura Húmeda',
          description: null,
          sortOrder: 1,
          chapterDirectTotal: 1000000,
          chapterDirectTotalSecondary: 800,
          incidencePercent: 100,
          subChapters: [
            {
              id: 'sub-1',
              chapterId: 'ch-1',
              code: 'R01.01',
              name: 'Hormigón Armado',
              description: null,
              sortOrder: 1,
              subChapterDirectTotal: 1000000,
              subChapterDirectTotalSecondary: 800,
              incidencePercent: 100,
              items: [
                {
                  id: 'itm-1',
                  subChapterId: 'sub-1',
                  sourceCatalogItemId: null,
                  code: 'R01.01.001',
                  name: 'Losa Maciza H30',
                  unit: 'm2',
                  takeoffQuantity: 100,
                  technicalDescription: 'Hormigón H30',
                  sortOrder: 1,
                  materialsUnitCost: 6000,
                  laborUnitCost: 4000,
                  equipmentUnitCost: 0,
                  subcontractUnitCost: 0,
                  itemDirectUnitCost: 10000,
                  itemDirectUnitCostSecondary: 8,
                  itemDirectTotal: 1000000,
                  itemDirectTotalSecondary: 800,
                  incidencePercent: 100,
                  lines: [
                    {
                      id: 'res-1',
                      sourceCatalogResourceId: null,
                      resourceCode: 'MAT-0001',
                      resourceType: 'Material',
                      resourceName: 'Hormigón H30 Secreto',
                      unit: 'm3',
                      currencyCode: 'ARS',
                      nativeUnitPrice: 6000,
                      unitPriceInBaseCurrency: 6000,
                      unitPriceInSecondaryCurrency: 4.8,
                      consumptionPerUnit: 1,
                      theoreticalWastePercent: 5,
                      effectiveQuantity: 1.05,
                      lineDirectCost: 6000,
                      lineDirectCostSecondary: 4.8,
                    },
                  ],
                },
              ],
            },
          ],
        },
      ],
    });

    vi.spyOn(globalThis, 'fetch').mockImplementation(async (input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      const method = init?.method ?? 'GET';

      if (recordingClientViewNetwork) {
        clientViewNetworkLog.push(url);
      }

      if (url === '/api/auth/login') {
        return jsonResponse({
          accessToken: 'jwt-e2e-admin',
          accessTokenExpiresAtUtc: expiresAt,
          refreshToken: 'refresh-e2e-admin',
          refreshTokenExpiresAtUtc: expiresAt,
          user: adminUser,
        });
      }
      if (url === '/api/auth/me') return jsonResponse(adminUser);
      if (url.startsWith('/api/admin/tenants')) {
        return jsonResponse([
          {
            id: 't-1',
            code: 'EST-001',
            name: 'Estudio Arquitectura E2E',
            taxId: '30-00000000-0',
            isActive: true,
            userCount: 2,
            createdAtUtc: '2026-12-01T00:00:00Z',
          },
        ]);
      }
      if (url.startsWith('/api/admin/users')) return jsonResponse([]);
      if (url.startsWith('/api/admin/audit-logs')) return jsonResponse([]);

      if (url === '/api/catalog/templates') {
        return jsonResponse([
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
            id: 'tpl-interiorismo',
            tenantId: null,
            scope: 'global',
            typology: 'INTERIORISMO',
            code: 'INTERIORISMO',
            name: 'Interiorismo y Equipamiento',
            description: 'Interiorismo',
            isSystemPreset: true,
            chapterCount: 12,
            itemCount: 56,
          },
        ]);
      }

      if (url === '/api/studio/profile') {
        return jsonResponse({
          id: 'st-1',
          tenantId: 't-1',
          studioName: 'Estudio Arquitectura E2E',
          professionalLicense: 'CPAU 1234',
          address: 'CABA',
          phone: '11-5555-0000',
          email: 'estudio@e2e.ar',
          hasLogo: false,
          logoFileName: null,
          logoContentType: null,
          defaultPaymentTerms: 'Mensual',
          defaultExclusions: '',
          defaultFooterText: '',
          updatedAtUtc: '2026-12-01T00:00:00Z',
        });
      }

      if (url === '/api/projects' && method === 'GET') {
        return jsonResponse(projectCreated ? [buildProjectSummary()] : []);
      }
      if (url === '/api/projects' && method === 'POST') {
        const parsed = JSON.parse(String(init?.body ?? '{}')) as { presetTemplateIds?: string[] };
        createdPresetIds = parsed.presetTemplateIds ?? [];
        projectCreated = true;
        return jsonResponse(buildProjectDetail(), 201);
      }
      if (url.startsWith('/api/projects/prj-e2e/versions/ver-e2e/freeze')) {
        versionStatus = 'CONGELADO';
        frozenHash = 'SHA256E2EFROZEN0001';
        return jsonResponse(buildProjectDetail().selectedVersion);
      }
      if (url === '/api/projects/prj-e2e' || url.startsWith('/api/projects/prj-e2e?')) {
        return jsonResponse(buildProjectDetail());
      }
      if (url.includes('/versions/ver-e2e/tree')) {
        return jsonResponse(buildTree());
      }
      if (url.includes('/versions/ver-e2e/professional-summary')) {
        return jsonResponse({
          directBudget: buildTree(),
          indirectCostItems: [
            {
              id: 'ind-1',
              code: 'IND-01',
              category: 'BENEFICIO',
              description: 'Beneficio Privado Secreto',
              calculationMode: 'PERCENTAGE_OF_DIRECT',
              value: 15,
              applicationOrder: 1,
              baseAmountAppliedPrimary: 1000000,
              calculatedAmountPrimary: 150000,
              calculatedAmountSecondary: 120,
              cumulativeSubtotalAfterPrimary: 1150000,
            },
          ],
          feeConfig: {
            feeMode: 'PERCENTAGE',
            feeBase: 'DIRECT_PLUS_INDIRECT',
            feeValue: 10,
            pensionContributionMode: 'PERCENTAGE_OF_FEES',
            pensionContributionValue: 10,
            collegeContributionMode: 'FIXED_GLOBAL',
            collegeContributionValue: 20000,
            clientGlobalIndirectLabel: 'Costos Indirectos, Gastos Generales y Gestión de Obra',
            showFeesAndContributionsInClientView: true,
          },
          directTotalPrimary: 1000000,
          directTotalSecondary: 800,
          indirectTotalPrimary: 150000,
          indirectTotalSecondary: 120,
          workSubtotalPrimary: 1150000,
          workSubtotalSecondary: 920,
          professionalFeesPrimary: 115000,
          professionalFeesSecondary: 92,
          pensionContributionPrimary: 11500,
          pensionContributionSecondary: 9.2,
          collegeContributionPrimary: 20000,
          collegeContributionSecondary: 16,
          totalFeesAndContributionsPrimary: 146500,
          totalFeesAndContributionsSecondary: 117.2,
          grandTotalPrimary: 1296500,
          grandTotalSecondary: 1037.2,
        });
      }
      if (url.includes('/versions/ver-e2e/client-view')) {
        return jsonResponse({
          budgetVersionId: 'ver-e2e',
          projectId: 'prj-e2e',
          versionCode: 'v1',
          type: 'BASE',
          status: versionStatus,
          baseCurrencyCode: 'ARS',
          secondaryCurrencyCode: 'USD',
          displayCurrencyCode: 'ARS',
          appliedExchangeRateValue: 1250,
          appliedExchangeRateDate: '2027-01-05',
          appliedExchangeRateType: 'MEP',
          directWorkTotalPrimary: 1000000,
          directWorkTotalSecondary: 800,
          globalIndirectCostItem: {
            code: 'IND-GLOBAL',
            label: 'Costos Indirectos, Gastos Generales y Gestión de Obra',
            amountPrimary: 150000,
            amountSecondary: 120,
            incidencePercent: 15,
          },
          workSubtotalPrimary: 1150000,
          workSubtotalSecondary: 920,
          feesAndContributions: {
            professionalFeesPrimary: 115000,
            professionalFeesSecondary: 92,
            pensionContributionPrimary: 11500,
            pensionContributionSecondary: 9.2,
            collegeContributionPrimary: 20000,
            collegeContributionSecondary: 16,
            totalPrimary: 146500,
            totalSecondary: 117.2,
          },
          clientGrandTotalPrimary: 1296500,
          clientGrandTotalSecondary: 1037.2,
          chapters: [
            {
              id: 'ch-1',
              code: 'R01',
              name: 'Estructura Húmeda',
              description: null,
              subtotalPrimary: 1000000,
              subtotalSecondary: 800,
              incidencePercent: 100,
              subChapters: [
                {
                  id: 'sub-1',
                  code: 'R01.01',
                  name: 'Hormigón Armado',
                  description: null,
                  subtotalPrimary: 1000000,
                  subtotalSecondary: 800,
                  incidencePercent: 100,
                  items: [
                    {
                      id: 'itm-1',
                      code: 'R01.01.001',
                      name: 'Losa Maciza H30',
                      unit: 'm2',
                      takeoffQuantity: 100,
                      technicalDescription: 'Hormigón H30',
                      unitPricePrimary: 10000,
                      unitPriceSecondary: 8,
                      subtotalPrimary: 1000000,
                      subtotalSecondary: 800,
                      incidencePercent: 100,
                    },
                  ],
                },
              ],
            },
          ],
        });
      }

      if (url.startsWith('/api/economics/exchange-rates')) {
        return jsonResponse([
          {
            id: 'fx-1',
            scope: 'tenant',
            baseCurrency: 'ARS',
            quoteCurrency: 'USD',
            effectiveDate: '2027-01-05',
            rate: 1250,
            rateType: 'MEP',
            sourceNote: 'BCRA E2E',
            createdAtUtc: '2027-01-05T00:00:00Z',
          },
        ]);
      }
      if (url.startsWith('/api/economics/indices')) {
        return jsonResponse([
          {
            id: 'idx-1',
            scope: 'tenant',
            indexType: 'ICC',
            periodYear: 2027,
            periodMonth: 1,
            periodCode: '2027-01',
            indexValue: 100,
            monthlyVariationPercent: 0,
            source: 'CAC',
            createdAtUtc: '2027-01-01T00:00:00Z',
          },
        ]);
      }

      if (url.includes('/variance-report')) {
        return jsonResponse({
          projectId: 'prj-e2e',
          budgetVersionId: 'ver-e2e',
          versionCode: 'v1',
          status: versionStatus,
          baseCurrencyCode: 'ARS',
          secondaryCurrencyCode: 'USD',
          appliedExchangeRateValue: 1250,
          appliedExchangeRateDate: '2027-01-05',
          budgetedTotalPrimary: 1000000,
          budgetedTotalSecondary: 800,
          actualPaidTotalPrimary: 1120000,
          actualPaidTotalSecondary: 896,
          economicVariancePrimary: 120000,
          economicVarianceSecondary: 96,
          economicVariancePercent: 12,
          varianceStatus: 'SOBRECOSTO',
          totalExcessWasteImpactPrimary: 60000,
          totalExcessWasteImpactSecondary: 48,
          totalExpensesCount: 1,
          chapters: [
            {
              chapterId: 'ch-1',
              code: 'R01',
              name: 'Estructura Húmeda',
              budgetedAmountPrimary: 1000000,
              budgetedAmountSecondary: 800,
              actualPaidAmountPrimary: 1120000,
              actualPaidAmountSecondary: 896,
              economicVariancePrimary: 120000,
              economicVarianceSecondary: 96,
              economicVariancePercent: 12,
              varianceStatus: 'SOBRECOSTO',
              subChapters: [],
            },
          ],
          allResourceWasteVariances: [],
        });
      }

      if (url.includes('/certificates/cert-e2e/triplicate-payload')) {
        return jsonResponse({
          studioName: 'Estudio Arquitectura E2E',
          studioRegistration: 'CPAU 1234',
          studioAddress: 'CABA',
          projectCode: 'PRY-2026-001',
          projectName: 'Casa E2E Integral',
          projectLocation: 'Vicente López',
          clientName: 'Comitente E2E',
          clientTaxId: '30-70000000-1',
          certificate: {
            id: 'cert-e2e',
            projectId: 'prj-e2e',
            budgetVersionId: 'ver-e2e',
            sequenceNumber: 1,
            certificateNumber: 'CERT-001',
            periodStart: '2027-01-01',
            periodEnd: '2027-01-31',
            issueDate: '2027-02-01',
            status: 'EMITIDO',
            baseCurrencyCode: 'ARS',
            secondaryCurrencyCode: 'USD',
            appliedExchangeRateValue: 1250,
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
            directCurrentPeriodAmount: 400000,
            directAccumulatedAmount: 400000,
            proportionalIndirectsAmount: 60000,
            proportionalFeesAmount: 0,
            subtotalBeforeAdjustment: 460000,
            indexAdjustmentAmount: 0,
            grossCurrentPeriodAmount: 460000,
            retentionFundAmount: 23000,
            advanceDeductionAmount: 0,
            netPayablePrimary: 437000,
            netPayableSecondary: 349.6,
            overallPreviousPercent: 0,
            overallCurrentPercent: 40,
            overallAccumulatedPercent: 40,
            frozenHashSha256: 'CERT-HASH',
            issuedAtUtc: '2027-02-01T00:00:00Z',
            voidedAtUtc: null,
            voidReason: null,
            createdAtUtc: '2027-02-01T00:00:00Z',
            lines: [],
          },
          copies: [
            {
              copyNumber: 1,
              copyLabel: 'ORIGINAL',
              recipientLabel: 'Comitente',
              signatureBlocks: [{ roleTitle: 'COMITENTE', counterpartyName: 'Comitente E2E', clarificationLine: 'Firma' }],
            },
            {
              copyNumber: 2,
              copyLabel: 'DUPLICADO',
              recipientLabel: 'Dirección Técnica',
              signatureBlocks: [{ roleTitle: 'COMITENTE', counterpartyName: 'Comitente E2E', clarificationLine: 'Firma' }],
            },
            {
              copyNumber: 3,
              copyLabel: 'TRIPLICADO',
              recipientLabel: 'Contratista',
              signatureBlocks: [{ roleTitle: 'COMITENTE', counterpartyName: 'Comitente E2E', clarificationLine: 'Firma' }],
            },
          ],
        });
      }

      if (url.includes('/certificates') && !url.includes('/export/')) {
        return jsonResponse([
          {
            id: 'cert-e2e',
            projectId: 'prj-e2e',
            budgetVersionId: 'ver-e2e',
            sequenceNumber: 1,
            certificateNumber: 'CERT-001',
            periodStart: '2027-01-01',
            periodEnd: '2027-01-31',
            issueDate: '2027-02-01',
            status: 'EMITIDO',
            baseCurrencyCode: 'ARS',
            secondaryCurrencyCode: 'USD',
            appliedExchangeRateValue: 1250,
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
            directCurrentPeriodAmount: 400000,
            directAccumulatedAmount: 400000,
            proportionalIndirectsAmount: 60000,
            proportionalFeesAmount: 0,
            subtotalBeforeAdjustment: 460000,
            indexAdjustmentAmount: 0,
            grossCurrentPeriodAmount: 460000,
            retentionFundAmount: 23000,
            advanceDeductionAmount: 0,
            netPayablePrimary: 437000,
            netPayableSecondary: 349.6,
            overallPreviousPercent: 0,
            overallCurrentPercent: 40,
            overallAccumulatedPercent: 40,
            frozenHashSha256: 'CERT-HASH',
            issuedAtUtc: '2027-02-01T00:00:00Z',
            voidedAtUtc: null,
            voidReason: null,
            createdAtUtc: '2027-02-01T00:00:00Z',
            lines: [],
          },
        ]);
      }

      if (url.includes('/gantt/tasks/') && url.endsWith('/crew') && method === 'PUT') {
        return jsonResponse({
          projectId: 'prj-e2e',
          budgetVersionId: 'ver-e2e',
          versionCode: 'v1',
          baseCurrencyCode: 'ARS',
          secondaryCurrencyCode: 'USD',
          budgetDirectTotalPrimary: 1120000,
          scheduledTotalPrimary: 1120000,
          projectStartDate: '2027-01-04',
          projectEndDate: '2027-01-22',
          totalDurationDays: 19,
          workdayHours: 8,
          includeSaturdays: false,
          holidays: [],
          totalWorkingDays: 15,
          totalCalendarDays: 19,
          totalRoundingRemainderDays: 0.5,
          totalRoundingSlackDays: 0.5,
          criticalTaskCount: 1,
          peakOfficials: 2,
          peakHelpers: 3,
          laborCostDeltaBase: 120000,
          laborCostDeltaSecondary: 96,
          dailyWorkforceHistogram: [
            {
              date: '2027-01-04',
              totalOfficials: 2,
              totalHelpers: 3,
              totalWorkers: 5,
              byTrade: [{ laborTrade: 'HORMIGON_ARMADO', officials: 2, helpers: 3, totalWorkers: 5 }],
            },
          ],
          tasks: [
            {
              id: 't-1',
              taskCode: 'T01',
              name: 'R01 — Estructura Húmeda',
              startDate: '2027-01-04',
              endDate: '2027-01-22',
              durationDays: 19,
              manualProgressPercent: 0,
              certifiedProgressPercent: 40,
              effectiveProgressPercent: 40,
              projectChapterId: 'ch-1',
              projectSubChapterId: null,
              projectItemId: null,
              linkedBudgetLevel: 'CHAPTER',
              linkedBudgetCode: 'R01',
              linkedBudgetName: 'Estructura Húmeda',
              linkedBudgetAmountPrimary: 1120000,
              linkedBudgetAmountSecondary: 896,
              predecessorTaskId: null,
              predecessorTaskCode: null,
              sortOrder: 1,
              taskLevel: 'CHAPTER_SUMMARY',
              parentSummaryTaskId: null,
              rawDurationDays: 14.5,
              scheduledDurationDays: 15,
              roundingRemainderDays: 0.5,
              totalFloatDays: 0,
              isCritical: true,
              dependencies: [],
            },
            {
              id: 't-2',
              taskCode: 'T02',
              name: 'R01.01.001 — Losa H°A°',
              startDate: '2027-01-04',
              endDate: '2027-01-22',
              durationDays: 19,
              manualProgressPercent: 0,
              certifiedProgressPercent: 40,
              effectiveProgressPercent: 40,
              projectChapterId: null,
              projectSubChapterId: null,
              projectItemId: 'it-1',
              linkedBudgetLevel: 'ITEM',
              linkedBudgetCode: 'R01.01.001',
              linkedBudgetName: 'Losa H°A°',
              linkedBudgetAmountPrimary: 1120000,
              linkedBudgetAmountSecondary: 896,
              predecessorTaskId: null,
              predecessorTaskCode: null,
              sortOrder: 2,
              taskLevel: 'ITEM',
              parentSummaryTaskId: 't-1',
              assignedOfficials: 2,
              assignedHelpers: 3,
              rawDurationDays: 14.5,
              scheduledDurationDays: 15,
              roundingRemainderDays: 0.5,
              totalFloatDays: 0,
              isCritical: true,
              laborTrade: 'HORMIGON_ARMADO',
              defaultOfficials: 2,
              defaultHelpers: 2,
              recommendedMaxCrews: 3,
              officialHoursPerUnit: 1.5,
              helperHoursPerUnit: 1.5,
              laborConditioningFactor: 1,
              itemQuantity: 154,
              itemUnit: 'm2',
              dependencies: [],
            },
          ],
          budgetLinks: [],
        });
      }

      if (url.includes('/gantt')) {
        return jsonResponse({
          projectId: 'prj-e2e',
          budgetVersionId: 'ver-e2e',
          versionCode: 'v1',
          baseCurrencyCode: 'ARS',
          secondaryCurrencyCode: 'USD',
          budgetDirectTotalPrimary: 1000000,
          scheduledTotalPrimary: 1000000,
          projectStartDate: '2027-01-04',
          projectEndDate: '2027-01-22',
          totalDurationDays: 19,
          workdayHours: 8,
          includeSaturdays: false,
          holidays: [],
          totalWorkingDays: 15,
          totalCalendarDays: 19,
          totalRoundingRemainderDays: 0.5,
          totalRoundingSlackDays: 0.5,
          criticalTaskCount: 1,
          peakOfficials: 2,
          peakHelpers: 2,
          dailyWorkforceHistogram: [
            {
              date: '2027-01-04',
              totalOfficials: 2,
              totalHelpers: 2,
              totalWorkers: 4,
              byTrade: [{ laborTrade: 'HORMIGON_ARMADO', officials: 2, helpers: 2, totalWorkers: 4 }],
            },
          ],
          tasks: [
            {
              id: 't-1',
              taskCode: 'T01',
              name: 'R01 — Estructura Húmeda',
              startDate: '2027-01-04',
              endDate: '2027-01-22',
              durationDays: 19,
              manualProgressPercent: 0,
              certifiedProgressPercent: 40,
              effectiveProgressPercent: 40,
              projectChapterId: 'ch-1',
              projectSubChapterId: null,
              projectItemId: null,
              linkedBudgetLevel: 'CHAPTER',
              linkedBudgetCode: 'R01',
              linkedBudgetName: 'Estructura Húmeda',
              linkedBudgetAmountPrimary: 1000000,
              linkedBudgetAmountSecondary: 800,
              predecessorTaskId: null,
              predecessorTaskCode: null,
              sortOrder: 1,
              taskLevel: 'CHAPTER_SUMMARY',
              parentSummaryTaskId: null,
              rawDurationDays: 14.5,
              scheduledDurationDays: 15,
              roundingRemainderDays: 0.5,
              totalFloatDays: 0,
              isCritical: true,
              dependencies: [],
            },
            {
              id: 't-2',
              taskCode: 'T02',
              name: 'R01.01.001 — Losa H°A°',
              startDate: '2027-01-04',
              endDate: '2027-01-22',
              durationDays: 19,
              manualProgressPercent: 0,
              certifiedProgressPercent: 40,
              effectiveProgressPercent: 40,
              projectChapterId: null,
              projectSubChapterId: null,
              projectItemId: 'it-1',
              linkedBudgetLevel: 'ITEM',
              linkedBudgetCode: 'R01.01.001',
              linkedBudgetName: 'Losa H°A°',
              linkedBudgetAmountPrimary: 1000000,
              linkedBudgetAmountSecondary: 800,
              predecessorTaskId: null,
              predecessorTaskCode: null,
              sortOrder: 2,
              taskLevel: 'ITEM',
              parentSummaryTaskId: 't-1',
              assignedOfficials: 2,
              assignedHelpers: 2,
              rawDurationDays: 14.5,
              scheduledDurationDays: 15,
              roundingRemainderDays: 0.5,
              totalFloatDays: 0,
              isCritical: true,
              laborTrade: 'HORMIGON_ARMADO',
              defaultOfficials: 2,
              defaultHelpers: 2,
              recommendedMaxCrews: 3,
              officialHoursPerUnit: 1.5,
              helperHoursPerUnit: 1.5,
              laborConditioningFactor: 1,
              itemQuantity: 154,
              itemUnit: 'm2',
              dependencies: [],
            },
          ],
          budgetLinks: [],
        });
      }

      if (url.includes('/investment-curve')) {
        curveQueries.push(url);
        const isIcc = url.includes('indexType=ICC');
        return jsonResponse({
          projectId: 'prj-e2e',
          budgetVersionId: 'ver-e2e',
          versionCode: 'v1',
          currencyMode: 'BASE',
          currencyCode: 'ARS',
          indexType: isIcc ? 'ICC' : 'NONE',
          baseIndexPeriodCode: isIcc ? '2027-01' : null,
          appliedExchangeRateValue: 1250,
          appliedExchangeRateDate: '2027-01-05',
          budgetDirectTotal: 1000000,
          scheduledPlannedTotal: 1000000,
          unscheduledBudgetAmount: 0,
          plannedAdjustedTotal: isIcc ? 1120000 : 1000000,
          certifiedTotal: 400000,
          actualPaidTotal: 1120000,
          points: [
            {
              periodCode: '2027-01',
              year: 2027,
              month: 1,
              indexFactorApplied: isIcc ? 1.12 : 1,
              plannedMonthly: 1000000,
              plannedCumulative: 1000000,
              plannedAdjustedMonthly: isIcc ? 1120000 : 1000000,
              plannedAdjustedCumulative: isIcc ? 1120000 : 1000000,
              certifiedMonthly: 400000,
              certifiedCumulative: 400000,
              actualPaidMonthly: 1120000,
              actualPaidCumulative: 1120000,
              certifiedVsPlannedVariance: -600000,
              actualVsPlannedVariance: 120000,
              actualVsCertifiedVariance: 720000,
            },
          ],
        });
      }

      if (url.includes('/export/pdf-client')) {
        exportedUrls.push('pdf-client');
        return binaryResponse('application/pdf', 'PRY-2026-001_v1_Presupuesto_Cliente.pdf');
      }
      if (url.includes('/export/pdf-professional')) {
        exportedUrls.push('pdf-professional');
        return binaryResponse('application/pdf', 'PRY-2026-001_v1_Presupuesto_Profesional.pdf');
      }
      if (url.includes('/export/excel')) {
        exportedUrls.push('excel');
        return binaryResponse(
          'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
          'PRY-2026-001_v1_Presupuesto_Profesional.xlsx',
        );
      }
      if (url.includes('/export/pdf-triplicate')) {
        exportedUrls.push('pdf-triplicate');
        return binaryResponse('application/pdf', 'PRY-2026-001_CERT-001_Triplicado.pdf');
      }

      return jsonResponse([]);
    });

    render(
      <MemoryRouter
        initialEntries={['/']}
        future={{ v7_startTransition: true, v7_relativeSplatPath: true }}
      >
        <AuthProvider>
          <AppRoutes />
        </AuthProvider>
      </MemoryRouter>,
    );

    // STEP 1: Landing -> Login -> Admin Panel -> Workspace
    expect(
      screen.getByRole('heading', { name: /Presupuestos, Control Económico/i }),
    ).toBeInTheDocument();
    fireEvent.click(screen.getAllByRole('link', { name: /Iniciar sesión/i })[0]);

    await waitFor(() => expect(screen.getByLabelText(/Correo electrónico/i)).toBeInTheDocument());
    fireEvent.change(screen.getByLabelText(/Correo electrónico/i), {
      target: { value: 'admin@archiplan.local' },
    });
    fireEvent.change(screen.getByLabelText(/Contraseña/i), {
      target: { value: 'Admin1234!' },
    });
    fireEvent.click(screen.getByRole('button', { name: /Ingresar/i }));

    await waitFor(() => expect(screen.getByRole('button', { name: 'ADMIN' })).toBeInTheDocument());
    fireEvent.click(screen.getByRole('button', { name: 'ADMIN' }));
    await waitFor(() => expect(screen.getByText(/Estudio Arquitectura E2E/i)).toBeInTheDocument());
    fireEvent.click(screen.getByRole('button', { name: 'Espacio obra' }));

    // STEP 2: Create Project selecting HUMEDA + INTERIORISMO presets
    await waitFor(() => expect(screen.getByRole('button', { name: 'Nuevo Proyecto' })).toBeInTheDocument());
    fireEvent.click(screen.getByRole('button', { name: 'Nuevo Proyecto' }));
    fireEvent.change(screen.getByLabelText(/Nombre del proyecto/i), {
      target: { value: 'Casa E2E Integral' },
    });
    fireEvent.change(screen.getByLabelText(/Ubicación de la obra/i), {
      target: { value: 'Vicente López' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Siguiente' }));

    await waitFor(() => {
      expect(screen.getByRole('button', { name: 'Clonar plantilla completa' })).toBeInTheDocument();
    });
    fireEvent.click(screen.getByRole('button', { name: 'Clonar plantilla completa' }));
    await waitFor(() => {
      expect(screen.getByText(/HUMEDA · Obra Húmeda/i)).toBeInTheDocument();
      expect(screen.getByText(/INTERIORISMO · Interiorismo/i)).toBeInTheDocument();
    });
    // Select both presets via their checkboxes
    const presetCheckboxes = screen.getAllByRole('checkbox');
    for (const cb of presetCheckboxes) {
      if (!(cb as HTMLInputElement).checked) {
        fireEvent.click(cb);
      }
    }
    fireEvent.click(screen.getByRole('button', { name: 'Siguiente' }));

    fireEvent.change(screen.getByLabelText(/Nombre del comitente/i), {
      target: { value: 'Comitente E2E' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Crear proyecto (v1)' }));

    await waitFor(() => {
      expect(screen.getByText('PRY-2026-001 · Casa E2E Integral')).toBeInTheDocument();
    });
    expect(createdPresetIds).toEqual(expect.arrayContaining(['tpl-humeda', 'tpl-interiorismo']));

    // STEP 3: Budget & APU + Economics (FX & ICC)
    fireEvent.click(screen.getByRole('tab', { name: 'PRESUPUESTO Y APU' }));
    await waitFor(() => expect(screen.getByText('Losa Maciza H30')).toBeInTheDocument());

    fireEvent.click(screen.getByRole('tab', { name: 'COSTOS E ÍNDICES' }));
    await waitFor(() => expect(screen.getByText(/BCRA E2E/i)).toBeInTheDocument());

    // STEP 4: Switch to Vista Cliente -> STRICT DOM & NETWORK SHIELD VERIFICATION
    fireEvent.click(screen.getByRole('tab', { name: 'PRESUPUESTO Y APU' }));
    await waitFor(() => expect(screen.getByRole('button', { name: 'Vista Cliente' })).toBeInTheDocument());

    recordingClientViewNetwork = true;
    fireEvent.click(screen.getByRole('button', { name: 'Vista Cliente' }));

    await waitFor(() => {
      expect(
        screen.getAllByText(/Costos Indirectos, Gastos Generales y Gestión de Obra/i).length,
      ).toBeGreaterThan(0);
    });
    recordingClientViewNetwork = false;

    expect(screen.queryByText(/Beneficio Privado Secreto/i)).not.toBeInTheDocument();
    expect(screen.queryByText(/MAT-0001/i)).not.toBeInTheDocument();
    expect(screen.queryByText(/Hormigón H30 Secreto/i)).not.toBeInTheDocument();
    expect(clientViewNetworkLog.some((u) => u.includes('/client-view'))).toBe(true);
    expect(clientViewNetworkLog.some((u) => u.includes('/professional-summary'))).toBe(false);

    // STEP 5: Freeze v1 -> verify read-only locked state
    fireEvent.click(screen.getByRole('tab', { name: 'INICIO / PROYECTOS' }));
    await waitFor(() => expect(screen.getByRole('button', { name: 'Abrir proyecto' })).toBeInTheDocument());
    fireEvent.click(screen.getByRole('button', { name: 'Abrir proyecto' }));
    await waitFor(() => expect(screen.getByRole('button', { name: 'Emitir / Congelar' })).toBeInTheDocument());
    fireEvent.click(screen.getByRole('button', { name: 'Emitir / Congelar' }));
    fireEvent.click(screen.getByRole('button', { name: 'Congelar definitivamente' }));

    await waitFor(() => {
      expect(screen.getByText(/SHA-256: SHA256E2EFROZEN0/i)).toBeInTheDocument();
      expect(screen.getByRole('button', { name: 'Sincronizar Precios Catálogo' })).toBeDisabled();
    });

    // STEP 6: Actual Execution & Variance View
    fireEvent.click(screen.getByRole('tab', { name: 'PRESUPUESTO Y APU' }));
    fireEvent.click(screen.getByRole('button', { name: 'Control Real y Desviaciones' }));
    await waitFor(() => expect(screen.getAllByText(/SOBRECOSTO/i).length).toBeGreaterThan(0));

    // STEP 7: Certificates -> Triplicate Preview Modal
    fireEvent.click(screen.getByRole('tab', { name: 'CERTIFICADOS' }));
    await waitFor(() => expect(screen.getByRole('button', { name: 'Vista Previa Triplicado' })).toBeInTheDocument());
    fireEvent.click(screen.getByRole('button', { name: 'Vista Previa Triplicado' }));
    await waitFor(() => {
      expect(screen.getByText('ORIGINAL')).toBeInTheDocument();
      expect(screen.getByText('DUPLICADO')).toBeInTheDocument();
      expect(screen.getByText('TRIPLICADO')).toBeInTheDocument();
    });
    fireEvent.keyDown(document, { key: 'Escape' });

    // STEP 8: Planning -> Gantt Rubro/Ítem, Ruta Crítica, Holgura por Redondeo, Modal Cuadrilla, Histograma MO & Curva S ICC
    fireEvent.click(screen.getByRole('tab', { name: 'PLANIFICACIÓN Y CURVAS' }));
    await waitFor(() => expect(screen.getByTestId('gantt-svg')).toBeInTheDocument());
    expect(screen.getByText('0,50 días')).toBeInTheDocument();
    expect(screen.getByText('15 días háb.')).toBeInTheDocument();

    // Expandir Rubro -> Desglose por Ítems y verificar barra crítica + modal de Cuadrilla
    fireEvent.click(screen.getByRole('button', { name: 'Desglose por Ítems' }));
    expect(screen.getByTestId('gantt-bar-T02')).toHaveAttribute('data-critical', 'true');
    expect(screen.getAllByText('CRÍTICA').length).toBeGreaterThan(0);

    const editButtons = screen.getAllByRole('button', { name: 'Cuadrilla / Editar' });
    fireEvent.click(editButtons[1]);
    await waitFor(() =>
      expect(screen.getByText('Cuadrilla, Duración y Precedencias de Tarea')).toBeInTheDocument(),
    );
    expect(screen.getByLabelText('Oficiales asignados')).toBeInTheDocument();
    expect(screen.getByLabelText('Ayudantes asignados')).toBeInTheDocument();
    fireEvent.keyDown(document, { key: 'Escape' });

    // Histograma MO
    fireEvent.click(screen.getByRole('tab', { name: 'Histograma MO' }));
    await waitFor(() => expect(screen.getByTestId('workforce-histogram-svg')).toBeInTheDocument());
    expect(screen.getByText('HORMIGON_ARMADO')).toBeInTheDocument();

    // Curva de Inversión S + ICC
    fireEvent.click(screen.getByRole('tab', { name: 'Curva de Inversión (S)' }));
    await waitFor(() => expect(screen.getByTestId('investment-curve-svg')).toBeInTheDocument());

    fireEvent.change(screen.getByLabelText('Índice de reexpresión'), {
      target: { value: 'ICC' },
    });
    await waitFor(() => {
      expect(screen.getByText('Curva de Inversión S · ARS · Índice ICC')).toBeInTheDocument();
    });
    expect(curveQueries.some((q) => q.includes('indexType=ICC'))).toBe(true);

    // STEP 9: Export -> All 4 Deliverables Download
    fireEvent.click(screen.getByRole('tab', { name: 'EXPORTACIÓN' }));
    await waitFor(() => {
      expect(screen.getByRole('button', { name: 'Descargar Certificado Triplicado' })).toBeEnabled();
    });

    fireEvent.click(screen.getByRole('button', { name: 'Descargar PDF Cliente' }));
    await waitFor(() => expect(exportedUrls).toContain('pdf-client'));

    fireEvent.click(screen.getByRole('button', { name: 'Descargar PDF Profesional' }));
    await waitFor(() => expect(exportedUrls).toContain('pdf-professional'));

    fireEvent.click(screen.getByRole('button', { name: 'Descargar Excel (.xlsx)' }));
    await waitFor(() => expect(exportedUrls).toContain('excel'));

    fireEvent.click(screen.getByRole('button', { name: 'Descargar Certificado Triplicado' }));
    await waitFor(() => expect(exportedUrls).toContain('pdf-triplicate'));
  });
});
