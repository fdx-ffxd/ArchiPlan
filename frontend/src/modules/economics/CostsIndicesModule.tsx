import { useCallback, useEffect, useState } from 'react';
import { FormField } from '../../components/ui/FormField';
import { KpiCard } from '../../components/ui/KpiCard';
import { ProjectContextBar } from '../../components/ui/ProjectContextBar';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCard } from '../../components/ui/TechnicalCard';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import { fetchCalculatedBudgetTree } from '../../services/budgetService';
import { fetchExchangeRates, fetchPriceIndices } from '../../services/economicsService';
import { fetchProjectDetail, fetchProjects } from '../../services/projectService';
import type { CalculatedBudgetTree, CurrencyDisplayMode } from '../../types/budget';
import type { ExchangeRateItem, PriceIndexItem } from '../../types/economics';
import type { BudgetVersionSummary, ProjectSummary } from '../../types/projects';
import { IndirectAndFeesModal } from '../financials/IndirectAndFeesModal';
import styles from './CostsIndicesModule.module.css';
import { CurrencyDisplayBar } from './CurrencyDisplayBar';
import {
  formatMoney,
  formatNumber,
  formatRangeNumber,
  formatSignedPercent,
} from '../../utils/formatters';
import { useNonceTrigger } from '../workspace/useNonceTrigger';
import { EconomicTransferModal } from './EconomicTransferModal';
import { ExchangeRateModal } from './ExchangeRateModal';
import { IndexationWizardModal } from './IndexationWizardModal';
import { PriceIndexModal } from './PriceIndexModal';

interface CostsIndicesModuleProps {
  initialProjectId?: string | null;
  initialVersionId?: string | null;
  canWriteGlobal: boolean;
  defaultScope: 'global' | 'tenant';
  currencyMode: CurrencyDisplayMode;
  onCurrencyModeChange: (mode: CurrencyDisplayMode) => void;
  openExchangeRateNonce: number;
  openPriceIndexNonce: number;
  openIndexationNonce: number;
  openTransferNonce: number;
  openIndirectsNonce?: number;
  onNotify: (code: string, message: string) => void;
}

export function CostsIndicesModule({
  initialProjectId,
  initialVersionId,
  canWriteGlobal,
  defaultScope,
  currencyMode,
  onCurrencyModeChange,
  openExchangeRateNonce,
  openPriceIndexNonce,
  openIndexationNonce,
  openTransferNonce,
  openIndirectsNonce = 0,
  onNotify,
}: CostsIndicesModuleProps) {
  const [projects, setProjects] = useState<ProjectSummary[]>([]);
  const [selectedProjectId, setSelectedProjectId] = useState<string>(initialProjectId ?? '');
  const [versions, setVersions] = useState<BudgetVersionSummary[]>([]);
  const [selectedVersionId, setSelectedVersionId] = useState<string>(initialVersionId ?? '');
  const [tree, setTree] = useState<CalculatedBudgetTree | null>(null);

  const [rates, setRates] = useState<ExchangeRateItem[]>([]);
  const [indices, setIndices] = useState<PriceIndexItem[]>([]);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const [fxModalOpen, setFxModalOpen] = useState(false);
  const [indexModalOpen, setIndexModalOpen] = useState(false);
  const [wizardOpen, setWizardOpen] = useState(false);
  const [transferOpen, setTransferOpen] = useState(false);
  const [indirectsOpen, setIndirectsOpen] = useState(false);

  const loadEconomicsData = useCallback(async () => {
    try {
      const [fxList, idxList] = await Promise.all([fetchExchangeRates(), fetchPriceIndices()]);
      setRates(fxList);
      setIndices(idxList);
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError
          ? error.message
          : 'No fue posible cargar tipos de cambio e índices.',
      );
    }
  }, []);

  const loadProjects = useCallback(async () => {
    try {
      const list = await fetchProjects();
      setProjects(list);
      setSelectedProjectId((prev) => {
        if (prev && list.some((p) => p.id === prev)) {
          return prev;
        }
        return list[0]?.id ?? '';
      });
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError ? error.message : 'No fue posible cargar proyectos.',
      );
    }
  }, []);

  const loadProjectVersions = useCallback(async (projectId: string, preferredVersionId?: string) => {
    if (!projectId) {
      setVersions([]);
      setSelectedVersionId('');
      setTree(null);
      return;
    }

    try {
      const detail = await fetchProjectDetail(projectId, preferredVersionId || undefined);
      setVersions(detail.versions);
      setSelectedVersionId((prev) => {
        if (preferredVersionId && detail.versions.some((v) => v.id === preferredVersionId)) {
          return preferredVersionId;
        }
        if (prev && detail.versions.some((v) => v.id === prev)) {
          return prev;
        }
        return detail.selectedVersion.id;
      });
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError ? error.message : 'No fue posible cargar versiones del proyecto.',
      );
    }
  }, []);

  const loadTree = useCallback(async (projectId: string, versionId: string) => {
    if (!projectId || !versionId) {
      setTree(null);
      return;
    }

    try {
      const calculated = await fetchCalculatedBudgetTree(projectId, versionId);
      setTree(calculated);
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError ? error.message : 'No fue posible cargar totales del proyecto.',
      );
    }
  }, []);

  useEffect(() => {
    void loadEconomicsData();
    void loadProjects();
  }, [loadEconomicsData, loadProjects]);

  useEffect(() => {
    if (selectedProjectId) {
      void loadProjectVersions(
        selectedProjectId,
        selectedProjectId === initialProjectId ? (initialVersionId ?? undefined) : undefined,
      );
    }
  }, [selectedProjectId, initialProjectId, initialVersionId, loadProjectVersions]);

  useEffect(() => {
    if (selectedProjectId && selectedVersionId) {
      void loadTree(selectedProjectId, selectedVersionId);
    }
  }, [selectedProjectId, selectedVersionId, loadTree]);

  useNonceTrigger(openExchangeRateNonce, true, () => setFxModalOpen(true));
  useNonceTrigger(openPriceIndexNonce, true, () => setIndexModalOpen(true));
  useNonceTrigger(openIndexationNonce, Boolean(tree), () => setWizardOpen(true));
  useNonceTrigger(openTransferNonce, true, () => setTransferOpen(true));
  useNonceTrigger(openIndirectsNonce, Boolean(tree), () => setIndirectsOpen(true));

  const ipcSeries = indices.filter((i) => i.indexType === 'IPC');
  const iccSeries = indices.filter((i) => i.indexType === 'ICC');

  return (
    <div className={styles.container}>
      {errorMessage ? (
        <div className={styles.errorBanner} role="alert">
          {errorMessage}
        </div>
      ) : null}

      <ProjectContextBar
        ariaLabel="Contexto bimonetario de proyecto y versión"
        left={
          <>
            <FormField label="Proyecto" htmlFor="eco-project-select" className={styles.selectWrap}>
              <TechnicalSelect
                id="eco-project-select"
                value={selectedProjectId}
                onChange={(e) => {
                  setSelectedProjectId(e.target.value);
                  setSelectedVersionId('');
                }}
              >
                {projects.length === 0 ? (
                  <option value="">Sin proyectos cargados</option>
                ) : (
                  projects.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.code} — {p.name}
                    </option>
                  ))
                )}
              </TechnicalSelect>
            </FormField>

            {versions.length > 0 ? (
              <FormField label="Versión" htmlFor="eco-version-select" className={styles.versionWrap}>
                <TechnicalSelect
                  id="eco-version-select"
                  value={selectedVersionId}
                  onChange={(e) => setSelectedVersionId(e.target.value)}
                >
                  {versions.map((v) => (
                    <option key={v.id} value={v.id}>
                      {v.versionCode} ({v.status})
                    </option>
                  ))}
                </TechnicalSelect>
              </FormField>
            ) : null}

            {tree ? (
              <div className={styles.badgeAnchor}>
                <StatusBadge
                  label={tree.status}
                  variant={tree.status === 'BORRADOR' ? 'outline' : 'solid'}
                />
              </div>
            ) : null}
          </>
        }
        right={
          tree ? (
            <CurrencyDisplayBar
              embedded
              baseCurrencyCode={tree.baseCurrencyCode}
              secondaryCurrencyCode={tree.secondaryCurrencyCode}
              appliedExchangeRateValue={tree.appliedExchangeRateValue}
              appliedExchangeRateDate={tree.appliedExchangeRateDate}
              appliedExchangeRateType={tree.appliedExchangeRateType}
              mode={currencyMode}
              onModeChange={onCurrencyModeChange}
              canChangeRate={tree.status === 'BORRADOR'}
              onRequestChangeRate={() => setFxModalOpen(true)}
            />
          ) : undefined
        }
      />

      {tree ? (
        <div className={styles.kpiGrid}>
          {currencyMode !== 'FOREIGN' ? (
            <KpiCard
              label={`Consolidado ${tree.baseCurrencyCode}`}
              value={formatMoney(tree.totalPrimaryCurrency, tree.baseCurrencyCode)}
              secondary={`Mat: ${formatMoney(tree.materialsDirectTotal, tree.baseCurrencyCode)} · MO: ${formatMoney(tree.laborDirectTotal, tree.baseCurrencyCode)}`}
              emphasis
            />
          ) : null}

          {currencyMode !== 'LOCAL' ? (
            <KpiCard
              label={`Consolidado ${tree.secondaryCurrencyCode}`}
              value={formatMoney(tree.totalSecondaryCurrency, tree.secondaryCurrencyCode)}
              secondary={`Mat: ${formatMoney(tree.materialsDirectTotalSecondary, tree.secondaryCurrencyCode)} · MO: ${formatMoney(tree.laborDirectTotalSecondary, tree.secondaryCurrencyCode)}`}
              emphasis={currencyMode === 'FOREIGN'}
            />
          ) : null}

          <KpiCard
            label="Tipo de Cambio Fijado"
            badge={
              <StatusBadge
                label={tree.appliedExchangeRateType}
                variant={tree.status === 'BORRADOR' ? 'outline' : 'solid'}
              />
            }
            value={`${formatRangeNumber(tree.appliedExchangeRateValue)} ${tree.baseCurrencyCode}`}
            secondary={`1 ${tree.secondaryCurrencyCode} · Fecha: ${tree.appliedExchangeRateDate}`}
          />
        </div>
      ) : null}

      <div className={styles.splitGrid}>
        <TechnicalCard
          code="FX-HIST"
          title="Historial de Tipos de Cambio Fechados"
          headerRight={<StatusBadge label={`${rates.length} REGISTROS`} variant="outline" />}
          actions={
            <TechnicalButton variant="secondary" size="sm" onClick={() => setFxModalOpen(true)}>
              Gestionar TC
            </TechnicalButton>
          }
        >
          <div className={styles.tableList}>
            {rates.map((r) => {
              const isApplied = tree?.exchangeRateId === r.id;
              return (
                <div
                  key={r.id}
                  className={`${styles.tableRow} ${isApplied ? styles.tableRowActive : ''}`}
                >
                  <div className={styles.rowPrimary}>
                    <span className={styles.monoStrong}>{r.effectiveDate}</span>
                    <span className={styles.mono}>
                      1 {r.quoteCurrency} = {formatRangeNumber(r.rate)} {r.baseCurrency}
                    </span>
                  </div>
                  <div className={styles.rowMeta}>
                    <span className={styles.meta}>
                      {r.scope}
                      {r.sourceNote ? ` · ${r.sourceNote}` : ''}
                    </span>
                    <StatusBadge
                      label={isApplied ? 'ACTIVO' : r.rateType}
                      variant={isApplied ? 'solid' : 'outline'}
                    />
                  </div>
                </div>
              );
            })}
          </div>
        </TechnicalCard>

        <TechnicalCard
          code="IDX-HIST"
          title="Series Históricas IPC e ICC"
          headerRight={
            <StatusBadge
              label={`IPC ${ipcSeries.length} · ICC ${iccSeries.length}`}
              variant="outline"
            />
          }
          actions={
            <TechnicalButton variant="secondary" size="sm" onClick={() => setIndexModalOpen(true)}>
              Cargar índice
            </TechnicalButton>
          }
        >
          <div className={styles.tableList}>
            {indices.slice(0, 12).map((idx) => (
              <div key={idx.id} className={styles.tableRow}>
                <div className={styles.rowPrimary}>
                  <span className={styles.monoStrong}>
                    {idx.indexType} · {idx.periodCode}
                  </span>
                  <span className={styles.mono}>Índice {formatNumber(idx.indexValue, 6)}</span>
                </div>
                <div className={styles.rowMeta}>
                  <span className={styles.meta}>
                    {idx.source} · {idx.scope}
                  </span>
                  <StatusBadge
                    label={formatSignedPercent(idx.monthlyVariationPercent)}
                    variant="outline"
                  />
                </div>
              </div>
            ))}
          </div>
        </TechnicalCard>
      </div>

      {fxModalOpen ? (
        <ExchangeRateModal
          rates={rates}
          activeTree={tree}
          canWriteGlobal={canWriteGlobal}
          defaultScope={defaultScope}
          onClose={() => setFxModalOpen(false)}
          onRateCreated={(created) => {
            setRates((prev) => [created, ...prev]);
            onNotify('FX', `Tipo de cambio ${created.rateType} (${created.effectiveDate}) registrado.`);
          }}
          onVersionRateAssigned={(updated) => {
            setTree(updated);
            onNotify(
              'FX-VER',
              `Tipo de cambio ${updated.appliedExchangeRateType} (${updated.appliedExchangeRateDate}) fijado en ${updated.versionCode}.`,
            );
          }}
        />
      ) : null}

      {indexModalOpen ? (
        <PriceIndexModal
          indices={indices}
          canWriteGlobal={canWriteGlobal}
          defaultScope={defaultScope}
          onClose={() => setIndexModalOpen(false)}
          onIndexCreated={(created) => {
            setIndices((prev) => [created, ...prev]);
            onNotify('IDX', `Índice ${created.indexType} ${created.periodCode} registrado.`);
          }}
        />
      ) : null}

      {wizardOpen && tree ? (
        <IndexationWizardModal
          activeTree={tree}
          indices={indices}
          onClose={() => setWizardOpen(false)}
          onApplied={(result) => {
            setWizardOpen(false);
            void loadTree(tree.projectId, tree.budgetVersionId);
            onNotify(
              'IDX-UPD',
              `Presupuesto actualizado por ${result.indexType} (factor ${formatNumber(result.factor, 6)}): ${result.affectedResourcesCount} insumo(s) recalculados.`,
            );
          }}
        />
      ) : null}

      {transferOpen ? (
        <EconomicTransferModal
          canWriteGlobal={canWriteGlobal}
          defaultScope={defaultScope}
          onClose={() => setTransferOpen(false)}
          onImported={(result) => {
            setTransferOpen(false);
            void loadEconomicsData();
            onNotify(
              'ECO-IO',
              `Importación aplicada: ${result.createdCount} altas, ${result.updatedCount} actualizaciones.`,
            );
          }}
        />
      ) : null}

      {indirectsOpen && tree ? (
        <IndirectAndFeesModal
          projectId={tree.projectId}
          versionId={tree.budgetVersionId}
          onClose={() => setIndirectsOpen(false)}
          onUpdated={(_, code, message) => {
            void loadTree(tree.projectId, tree.budgetVersionId);
            onNotify(code, message);
          }}
        />
      ) : null}
    </div>
  );
}
