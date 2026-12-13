import { useCallback, useEffect, useMemo, useState } from 'react';
import { ConfirmDialog } from '../../components/ui/ConfirmDialog';
import { FormField } from '../../components/ui/FormField';
import { KpiCard } from '../../components/ui/KpiCard';
import { ProjectContextBar } from '../../components/ui/ProjectContextBar';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import {
  deleteBudgetChapter,
  deleteBudgetItem,
  deleteBudgetSubChapter,
  fetchCalculatedBudgetTree,
} from '../../services/budgetService';
import { fetchProjectDetail, fetchProjects } from '../../services/projectService';
import type {
  CalculatedBudgetTree,
  CalculatedChapter,
  CalculatedItem,
  CalculatedSubChapter,
  CurrencyDisplayMode,
} from '../../types/budget';
import { getLaborTradeLabel } from '../../types/catalog';
import type { BudgetViewMode } from '../../types/financials';
import type { BudgetVersionSummary, ProjectSummary } from '../../types/projects';
import { CurrencyDisplayBar } from '../economics/CurrencyDisplayBar';
import { ActualExpenseModal } from '../execution/ActualExpenseModal';
import { VarianceReportPanel } from '../execution/VarianceReportPanel';
import { ClientBudgetPreview } from '../financials/ClientBudgetPreview';
import { IndirectAndFeesModal } from '../financials/IndirectAndFeesModal';
import { useNonceTrigger } from '../workspace/useNonceTrigger';
import { ApuEditorModal } from './ApuEditorModal';
import {
  BudgetChapterModal,
  BudgetItemModal,
  BudgetSubChapterModal,
} from './BudgetStructureModals';
import { CatalogQuickPickerModal } from './CatalogQuickPickerModal';
import {
  formatCurrencyDisplay,
  formatMoney,
  formatNumber,
  formatPercent,
} from '../../utils/formatters';
import styles from './BudgetModule.module.css';

interface BudgetModuleProps {
  initialProjectId?: string | null;
  initialVersionId?: string | null;
  openCatalogPickerNonce?: number;
  openNewChapterNonce?: number;
  openIndirectsNonce?: number;
  refreshNonce?: number;
  viewMode?: BudgetViewMode;
  showVarianceView?: boolean;
  currencyMode?: CurrencyDisplayMode;
  onCurrencyModeChange?: (mode: CurrencyDisplayMode) => void;
  onDraftStateChange?: (isDraft: boolean) => void;
  onOpenExchangeRate?: (projectId: string, versionId: string) => void;
  onNotify: (code: string, message: string) => void;
}

type PendingDelete =
  | { kind: 'chapter'; id: string; label: string }
  | { kind: 'subchapter'; id: string; label: string }
  | { kind: 'item'; id: string; label: string };

export function BudgetModule({
  initialProjectId = null,
  initialVersionId = null,
  openCatalogPickerNonce = 0,
  openNewChapterNonce = 0,
  openIndirectsNonce = 0,
  refreshNonce = 0,
  viewMode = 'PROFESSIONAL',
  showVarianceView = false,
  currencyMode: controlledCurrencyMode,
  onCurrencyModeChange,
  onDraftStateChange,
  onOpenExchangeRate,
  onNotify,
}: BudgetModuleProps) {
  const [internalCurrencyMode, setInternalCurrencyMode] = useState<CurrencyDisplayMode>('LOCAL');
  const [indirectsModalOpen, setIndirectsModalOpen] = useState(false);
  const [catalogPickerOpen, setCatalogPickerOpen] = useState(false);
  const [expenseModalItem, setExpenseModalItem] = useState<CalculatedItem | null>(null);
  const currencyMode = controlledCurrencyMode ?? internalCurrencyMode;
  const handleCurrencyModeChange = (next: CurrencyDisplayMode) => {
    setInternalCurrencyMode(next);
    onCurrencyModeChange?.(next);
  };
  const [projects, setProjects] = useState<ProjectSummary[]>([]);
  const [selectedProjectId, setSelectedProjectId] = useState<string>(initialProjectId ?? '');
  const [versions, setVersions] = useState<BudgetVersionSummary[]>([]);
  const [selectedVersionId, setSelectedVersionId] = useState<string>(initialVersionId ?? '');
  const [tree, setTree] = useState<CalculatedBudgetTree | null>(null);

  const [expandedChapters, setExpandedChapters] = useState<Record<string, boolean>>({});
  const [loading, setLoading] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const [chapterModal, setChapterModal] = useState<{
    open: boolean;
    editing: CalculatedChapter | null;
  }>({ open: false, editing: null });
  const [subChapterModal, setSubChapterModal] = useState<{
    parent: CalculatedChapter | null;
    editing: CalculatedSubChapter | null;
  }>({ parent: null, editing: null });
  const [itemModal, setItemModal] = useState<{
    parent: CalculatedSubChapter | null;
    editing: CalculatedItem | null;
  }>({ parent: null, editing: null });
  const [apuItemId, setApuItemId] = useState<string | null>(null);
  const [pendingDelete, setPendingDelete] = useState<PendingDelete | null>(null);
  const [deleting, setDeleting] = useState(false);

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

    setLoading(true);
    setErrorMessage(null);
    try {
      const calculated = await fetchCalculatedBudgetTree(projectId, versionId);
      setTree(calculated);
      if (calculated.chapters.length > 0) {
        setExpandedChapters((prev) =>
          Object.keys(prev).length === 0 ? { [calculated.chapters[0].id]: true } : prev,
        );
      }
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError ? error.message : 'Error al cargar el árbol calculado.',
      );
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadProjects();
  }, [loadProjects]);

  useEffect(() => {
    if (initialProjectId) {
      setSelectedProjectId(initialProjectId);
    }
    if (initialVersionId) {
      setSelectedVersionId(initialVersionId);
    }
  }, [initialProjectId, initialVersionId]);

  useEffect(() => {
    if (selectedProjectId) {
      void loadProjectVersions(
        selectedProjectId,
        selectedProjectId === initialProjectId ? (initialVersionId ?? undefined) : undefined,
      );
    }
  }, [selectedProjectId, initialProjectId, initialVersionId, loadProjectVersions]);

  useEffect(() => {
    if (viewMode === 'CLIENT') {
      setTree(null);
      return;
    }
    if (selectedProjectId && selectedVersionId) {
      void loadTree(selectedProjectId, selectedVersionId);
    }
  }, [selectedProjectId, selectedVersionId, refreshNonce, viewMode, loadTree]);

  useNonceTrigger(
    openCatalogPickerNonce,
    viewMode === 'PROFESSIONAL' && tree?.status === 'BORRADOR',
    () => setCatalogPickerOpen(true),
  );

  useNonceTrigger(
    openNewChapterNonce,
    viewMode === 'PROFESSIONAL' && tree?.status === 'BORRADOR',
    () => setChapterModal({ open: true, editing: null }),
  );

  useNonceTrigger(
    openIndirectsNonce,
    Boolean(selectedProjectId && selectedVersionId),
    () => setIndirectsModalOpen(true),
  );

  const isDraft = tree?.status === 'BORRADOR';

  useEffect(() => {
    if (tree) {
      onDraftStateChange?.(tree.status === 'BORRADOR');
    }
  }, [tree, onDraftStateChange]);

  const activeApuItem = useMemo<CalculatedItem | null>(() => {
    if (!apuItemId || !tree) {
      return null;
    }
    for (const ch of tree.chapters) {
      for (const sub of ch.subChapters) {
        const found = sub.items.find((i) => i.id === apuItemId);
        if (found) {
          return found;
        }
      }
    }
    return null;
  }, [apuItemId, tree]);

  const handleTreeMutation = (updatedTree: CalculatedBudgetTree, code: string, message: string) => {
    setTree(updatedTree);
    onNotify(code, message);
  };

  const handleConfirmDelete = async () => {
    if (!pendingDelete || !selectedProjectId || !selectedVersionId) {
      return;
    }

    setDeleting(true);
    setErrorMessage(null);
    try {
      let updated: CalculatedBudgetTree;
      if (pendingDelete.kind === 'chapter') {
        updated = await deleteBudgetChapter(selectedProjectId, selectedVersionId, pendingDelete.id);
      } else if (pendingDelete.kind === 'subchapter') {
        updated = await deleteBudgetSubChapter(
          selectedProjectId,
          selectedVersionId,
          pendingDelete.id,
        );
      } else {
        updated = await deleteBudgetItem(selectedProjectId, selectedVersionId, pendingDelete.id);
      }
      setPendingDelete(null);
      handleTreeMutation(updated, 'DEL', `Elemento ${pendingDelete.label} eliminado y totales recalculados.`);
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al eliminar elemento.');
    } finally {
      setDeleting(false);
    }
  };

  if (projects.length === 0 && !loading) {
    return (
      <div className={styles.emptyState}>
        Cree primero un proyecto desde la pestaña INICIO / PROYECTOS para trabajar en Presupuesto y
        APU.
      </div>
    );
  }

  return (
    <div className={styles.container}>
      <ProjectContextBar
        ariaLabel="Selector de proyecto, versión y moneda"
        left={
          <>
            <FormField label="Proyecto" htmlFor="budget-prj-select" className={styles.projectWrap}>
              <TechnicalSelect
                id="budget-prj-select"
                value={selectedProjectId}
                onChange={(e) => {
                  setSelectedVersionId('');
                  setExpandedChapters({});
                  setSelectedProjectId(e.target.value);
                }}
              >
                {projects.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.code} — {p.name}
                  </option>
                ))}
              </TechnicalSelect>
            </FormField>

            <FormField label="Versión" htmlFor="budget-ver-select" className={styles.versionWrap}>
              <TechnicalSelect
                id="budget-ver-select"
                value={selectedVersionId}
                onChange={(e) => {
                  setExpandedChapters({});
                  setSelectedVersionId(e.target.value);
                }}
              >
                {versions.map((v) => (
                  <option key={v.id} value={v.id}>
                    {v.versionCode} ({v.type} · {v.status})
                  </option>
                ))}
              </TechnicalSelect>
            </FormField>

            {tree ? (
              <div className={styles.badgeAnchor}>
                <StatusBadge
                  label={tree.status}
                  variant={
                    tree.status === 'CONGELADO'
                      ? 'solid'
                      : tree.status === 'EMITIDO'
                        ? 'subtle'
                        : 'outline'
                  }
                />
              </div>
            ) : null}
          </>
        }
        right={
          viewMode === 'CLIENT' ? (
            <StatusBadge label="VISTA CLIENTE" variant="solid" />
          ) : tree && !showVarianceView ? (
            <CurrencyDisplayBar
              embedded
              baseCurrencyCode={tree.baseCurrencyCode}
              secondaryCurrencyCode={tree.secondaryCurrencyCode}
              appliedExchangeRateValue={tree.appliedExchangeRateValue}
              appliedExchangeRateDate={tree.appliedExchangeRateDate}
              appliedExchangeRateType={tree.appliedExchangeRateType}
              mode={currencyMode}
              onModeChange={handleCurrencyModeChange}
              canChangeRate={isDraft && Boolean(onOpenExchangeRate)}
              onRequestChangeRate={
                onOpenExchangeRate
                  ? () => onOpenExchangeRate(tree.projectId, tree.budgetVersionId)
                  : undefined
              }
            />
          ) : undefined
        }
      />

      {errorMessage ? (
        <div className={styles.errorBox} role="alert">
          {errorMessage}
        </div>
      ) : null}

      {viewMode === 'CLIENT' && selectedProjectId && selectedVersionId ? (
        <ClientBudgetPreview
          projectId={selectedProjectId}
          versionId={selectedVersionId}
          currencyMode={currencyMode}
          onCurrencyModeChange={handleCurrencyModeChange}
        />
      ) : showVarianceView && selectedProjectId && selectedVersionId ? (
        <VarianceReportPanel
          projectId={selectedProjectId}
          versionId={selectedVersionId}
          currencyMode={currencyMode}
          onCurrencyModeChange={handleCurrencyModeChange}
          onNotify={onNotify}
        />
      ) : tree ? (
        <>
          <div className={styles.kpiGrid} aria-label="Totales directos discriminados">
            <KpiCard
              label="Total Costo Directo"
              value={formatCurrencyDisplay(
                tree.totalPrimaryCurrency,
                tree.totalSecondaryCurrency,
                tree.baseCurrencyCode,
                tree.secondaryCurrencyCode,
                currencyMode,
              )}
              secondary={`Versión ${tree.versionCode} · ${tree.chapters.length} rubro(s)`}
              emphasis
            />
            <KpiCard
              label="Materiales (MAT)"
              value={formatCurrencyDisplay(
                tree.materialsDirectTotal,
                tree.materialsDirectTotalSecondary,
                tree.baseCurrencyCode,
                tree.secondaryCurrencyCode,
                currencyMode,
              )}
            />
            <KpiCard
              label="Mano de Obra (MO)"
              value={formatCurrencyDisplay(
                tree.laborDirectTotal,
                tree.laborDirectTotalSecondary,
                tree.baseCurrencyCode,
                tree.secondaryCurrencyCode,
                currencyMode,
              )}
            />
            <KpiCard
              label="Equipos y Subcontratos"
              value={formatCurrencyDisplay(
                tree.equipmentDirectTotal + tree.subcontractDirectTotal,
                tree.equipmentDirectTotalSecondary + tree.subcontractDirectTotalSecondary,
                tree.baseCurrencyCode,
                tree.secondaryCurrencyCode,
                currencyMode,
              )}
              secondary={`EQ ${formatNumber(tree.equipmentDirectTotal)} · SC ${formatNumber(tree.subcontractDirectTotal)}`}
            />
          </div>

          {tree.chapters.length === 0 ? (
            <div className={styles.emptyState}>
              <p className={styles.emptyText}>
                Esta versión no contiene rubros. Seleccione rubros e ítems desde los 5 catálogos
                preestablecidos o cree un rubro manual para iniciar el presupuesto.
              </p>
              {isDraft ? (
                <div className={styles.emptyActions}>
                  <TechnicalButton
                    variant="primary"
                    size="md"
                    onClick={() => setCatalogPickerOpen(true)}
                  >
                    Agregar desde catálogo
                  </TechnicalButton>
                  <TechnicalButton
                    variant="secondary"
                    size="md"
                    onClick={() => setChapterModal({ open: true, editing: null })}
                  >
                    + Nuevo Rubro
                  </TechnicalButton>
                </div>
              ) : null}
            </div>
          ) : (
            <>
              {isDraft ? (
                <div className={styles.actionStrip}>
                  <span className={styles.actionSummary}>
                    Estructura presupuestaria · {tree.chapters.length} rubro(s)
                  </span>
                  <div className={styles.rightGroup}>
                    <TechnicalButton
                      variant="primary"
                      size="sm"
                      onClick={() => setCatalogPickerOpen(true)}
                    >
                      Agregar desde catálogo
                    </TechnicalButton>
                  </div>
                </div>
              ) : null}

              <div className={styles.chapterList}>
              {tree.chapters.map((chapter) => {
                const isOpen = Boolean(expandedChapters[chapter.id]);
                return (
                  <section key={chapter.id} className={styles.chapterCard}>
                    <div className={styles.chapterHeader}>
                      <TechnicalButton
                        variant="ghost"
                        size="sm"
                        aria-expanded={isOpen}
                        onClick={() =>
                          setExpandedChapters((prev) => ({
                            ...prev,
                            [chapter.id]: !prev[chapter.id],
                          }))
                        }
                      >
                        <span className={styles.mono}>{isOpen ? '[-]' : '[+]'}</span>
                        <span className={styles.codeLabel}>{chapter.code}</span>
                        <span>{chapter.name}</span>
                      </TechnicalButton>

                      <div className={styles.rightGroup}>
                        <StatusBadge
                          label={formatCurrencyDisplay(
                            chapter.chapterDirectTotal,
                            chapter.chapterDirectTotalSecondary,
                            tree.baseCurrencyCode,
                            tree.secondaryCurrencyCode,
                            currencyMode,
                          )}
                          variant="solid"
                        />
                        <StatusBadge
                          label={`INC ${formatPercent(chapter.incidencePercent)}`}
                          variant="outline"
                        />
                        {isDraft ? (
                          <>
                            <TechnicalButton
                              variant="secondary"
                              size="sm"
                              onClick={() =>
                                setSubChapterModal({ parent: chapter, editing: null })
                              }
                            >
                              + Subrubro
                            </TechnicalButton>
                            <TechnicalButton
                              variant="secondary"
                              size="sm"
                              onClick={() => setChapterModal({ open: true, editing: chapter })}
                            >
                              Editar
                            </TechnicalButton>
                            <TechnicalButton
                              variant="danger"
                              size="sm"
                              onClick={() =>
                                setPendingDelete({
                                  kind: 'chapter',
                                  id: chapter.id,
                                  label: chapter.code,
                                })
                              }
                            >
                              Eliminar
                            </TechnicalButton>
                          </>
                        ) : null}
                      </div>
                    </div>

                    {isOpen ? (
                      <div className={styles.nested}>
                        {chapter.subChapters.map((sub) => (
                          <div key={sub.id} className={styles.subChapterCard}>
                            <div className={styles.subChapterHeader}>
                              <div className={styles.subTitle}>
                                <span className={styles.codeLabel}>{sub.code}</span>
                                <strong>{sub.name}</strong>
                              </div>
                              <div className={styles.rightGroup}>
                                <StatusBadge
                                  label={formatMoney(sub.subChapterDirectTotal, tree.baseCurrencyCode)}
                                  variant="subtle"
                                />
                                <StatusBadge
                                  label={formatPercent(sub.incidencePercent)}
                                  variant="outline"
                                />
                                {isDraft ? (
                                  <>
                                    <TechnicalButton
                                      variant="secondary"
                                      size="sm"
                                      onClick={() => setItemModal({ parent: sub, editing: null })}
                                    >
                                      + Ítem
                                    </TechnicalButton>
                                    <TechnicalButton
                                      variant="secondary"
                                      size="sm"
                                      onClick={() =>
                                        setSubChapterModal({ parent: chapter, editing: sub })
                                      }
                                    >
                                      Editar
                                    </TechnicalButton>
                                    <TechnicalButton
                                      variant="danger"
                                      size="sm"
                                      onClick={() =>
                                        setPendingDelete({
                                          kind: 'subchapter',
                                          id: sub.id,
                                          label: sub.code,
                                        })
                                      }
                                    >
                                      Eliminar
                                    </TechnicalButton>
                                  </>
                                ) : null}
                              </div>
                            </div>

                            <div className={styles.nested}>
                              {sub.items.map((item) => {
                                const stdHours = item.standardLaborHoursPerUnit ?? 0;
                                const factor = item.laborConditioningFactor ?? 1;
                                const effectiveHours =
                                  item.effectiveLaborHoursPerUnit ?? stdHours * factor;
                                return (
                                  <article key={item.id} className={styles.itemCard}>
                                    <div className={styles.itemHeader}>
                                      <div className={styles.subTitle}>
                                        <span className={styles.codeLabel}>{item.code}</span>
                                        <strong>{item.name}</strong>
                                        <span className={styles.mono}>({item.unit})</span>
                                        {item.itemDirectUnitCost === 0 ? (
                                          <StatusBadge label="SIN PRECIO" variant="outline" />
                                        ) : null}
                                      </div>
                                      <div className={styles.rightGroup}>
                                        <TechnicalButton
                                          variant="primary"
                                          size="sm"
                                          onClick={() => setApuItemId(item.id)}
                                        >
                                          APU ({item.lines.length})
                                        </TechnicalButton>
                                        <TechnicalButton
                                          variant="secondary"
                                          size="sm"
                                          onClick={() => setExpenseModalItem(item)}
                                        >
                                          Pago / Real
                                        </TechnicalButton>
                                        {isDraft ? (
                                          <>
                                            <TechnicalButton
                                              variant="secondary"
                                              size="sm"
                                              onClick={() =>
                                                setItemModal({ parent: sub, editing: item })
                                              }
                                            >
                                              Editar Cómputo e Ítem
                                            </TechnicalButton>
                                            <TechnicalButton
                                              variant="danger"
                                              size="sm"
                                              onClick={() =>
                                                setPendingDelete({
                                                  kind: 'item',
                                                  id: item.id,
                                                  label: item.code,
                                                })
                                              }
                                            >
                                              Eliminar
                                            </TechnicalButton>
                                          </>
                                        ) : null}
                                      </div>
                                    </div>

                                    {item.laborTrade || effectiveHours > 0 ? (
                                      <div className={styles.itemLaborMeta}>
                                        <span>
                                          Gremio: <strong>{getLaborTradeLabel(item.laborTrade)}</strong>
                                        </span>
                                        {item.crewComposition ? (
                                          <span>Cuadrilla: {item.crewComposition}</span>
                                        ) : null}
                                        {effectiveHours > 0 ? (
                                          <span className={styles.mono}>
                                            MO: {formatNumber(effectiveHours)} hs/{item.unit}
                                          </span>
                                        ) : null}
                                      </div>
                                    ) : null}

                                    <div className={styles.itemMetrics}>
                                      <div>
                                        <span className={styles.metricLabel}>Cómputo</span>
                                        {formatNumber(item.takeoffQuantity, 4)} {item.unit}
                                      </div>
                                      <div>
                                        <span className={styles.metricLabel}>PU Materiales</span>
                                        {formatNumber(item.materialsUnitCost)}
                                      </div>
                                      <div>
                                        <span className={styles.metricLabel}>PU Mano de Obra</span>
                                        {formatNumber(item.laborUnitCost)}
                                      </div>
                                      <div>
                                        <span className={styles.metricLabel}>PU Directo</span>
                                        {formatNumber(item.itemDirectUnitCost)}
                                      </div>
                                      <div>
                                        <span className={styles.metricLabel}>Subtotal Directo</span>
                                        {formatMoney(item.itemDirectTotal, tree.baseCurrencyCode)}
                                      </div>
                                      <div>
                                        <span className={styles.metricLabel}>Incidencia</span>
                                        {formatPercent(item.incidencePercent)}
                                      </div>
                                    </div>
                                  </article>
                                );
                              })}
                            </div>
                          </div>
                        ))}
                      </div>
                    ) : null}
                  </section>
                );
              })}
              </div>
            </>
          )}
        </>
      ) : loading ? (
        <div className={styles.emptyState}>Calculando árbol del presupuesto...</div>
      ) : null}

      {chapterModal.open && selectedProjectId && selectedVersionId && tree ? (
        <BudgetChapterModal
          projectId={selectedProjectId}
          versionId={selectedVersionId}
          editingChapter={chapterModal.editing}
          nextSortOrder={tree.chapters.length + 1}
          onClose={() => setChapterModal({ open: false, editing: null })}
          onSaved={(updated, msg) => {
            setChapterModal({ open: false, editing: null });
            handleTreeMutation(updated, 'RUB', msg);
          }}
        />
      ) : null}

      {subChapterModal.parent && selectedProjectId && selectedVersionId ? (
        <BudgetSubChapterModal
          projectId={selectedProjectId}
          versionId={selectedVersionId}
          parentChapter={subChapterModal.parent}
          editingSubChapter={subChapterModal.editing}
          onClose={() => setSubChapterModal({ parent: null, editing: null })}
          onSaved={(updated, msg) => {
            setSubChapterModal({ parent: null, editing: null });
            handleTreeMutation(updated, 'SUB', msg);
          }}
        />
      ) : null}

      {itemModal.parent && selectedProjectId && selectedVersionId ? (
        <BudgetItemModal
          projectId={selectedProjectId}
          versionId={selectedVersionId}
          parentSubChapter={itemModal.parent}
          editingItem={itemModal.editing}
          onClose={() => setItemModal({ parent: null, editing: null })}
          onSaved={(updated, msg) => {
            setItemModal({ parent: null, editing: null });
            handleTreeMutation(updated, 'ITM', msg);
          }}
        />
      ) : null}

      {activeApuItem && tree && selectedProjectId && selectedVersionId ? (
        <ApuEditorModal
          projectId={selectedProjectId}
          versionId={selectedVersionId}
          baseCurrencyCode={tree.baseCurrencyCode}
          isDraft={isDraft}
          item={activeApuItem}
          onClose={() => setApuItemId(null)}
          onTreeUpdated={(updated, msg) => handleTreeMutation(updated, 'APU', msg)}
        />
      ) : null}

      {pendingDelete ? (
        <ConfirmDialog
          title={`Eliminar ${pendingDelete.label}`}
          message={`Se eliminará ${pendingDelete.label} y todos sus elementos hijos. Los subtotales e incidencias del presupuesto se recalcularán automáticamente.`}
          confirmLabel="Eliminar y recalcular"
          busy={deleting}
          onCancel={() => setPendingDelete(null)}
          onConfirm={() => void handleConfirmDelete()}
        />
      ) : null}

      {indirectsModalOpen && selectedProjectId && selectedVersionId ? (
        <IndirectAndFeesModal
          projectId={selectedProjectId}
          versionId={selectedVersionId}
          onClose={() => setIndirectsModalOpen(false)}
          onUpdated={(updated, code, msg) => {
            if (viewMode === 'PROFESSIONAL') {
              setTree(updated.directBudget);
            }
            onNotify(code, msg);
          }}
        />
      ) : null}

      {catalogPickerOpen && selectedProjectId && selectedVersionId && tree ? (
        <CatalogQuickPickerModal
          projectId={selectedProjectId}
          versionId={selectedVersionId}
          versionCode={tree.versionCode}
          onClose={() => setCatalogPickerOpen(false)}
          onImported={(result) => {
            setCatalogPickerOpen(false);
            setExpandedChapters((prev) => {
              const next = { ...prev };
              for (const ch of result.tree.chapters) {
                next[ch.id] = true;
              }
              return next;
            });
            handleTreeMutation(
              result.tree,
              'CAT-IMP',
              `Se incorporaron ${result.importedItemsCount} ítem(s) desde el catálogo maestro.`,
            );
          }}
        />
      ) : null}

      {expenseModalItem && tree && selectedProjectId && selectedVersionId ? (
        <ActualExpenseModal
          projectId={selectedProjectId}
          versionId={selectedVersionId}
          itemId={expenseModalItem.id}
          itemCode={expenseModalItem.code}
          itemName={expenseModalItem.name}
          baseCurrencyCode={tree.baseCurrencyCode}
          secondaryCurrencyCode={tree.secondaryCurrencyCode}
          defaultExchangeRate={tree.appliedExchangeRateValue}
          apuLines={expenseModalItem.lines}
          onClose={() => setExpenseModalItem(null)}
          onChanged={(code, msg) => onNotify(code, msg)}
        />
      ) : null}
    </div>
  );
}
