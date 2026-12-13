import { useCallback, useEffect, useMemo, useState } from 'react';
import { useNonceTrigger } from '../workspace/useNonceTrigger';
import { formatMoney, formatNumber, formatPercent } from '../../utils/formatters';
import { DataField } from '../../components/ui/DataField';
import { ProjectContextBar } from '../../components/ui/ProjectContextBar';
import { SegmentedControl } from '../../components/ui/SegmentedControl';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCard } from '../../components/ui/TechnicalCard';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import {
  fetchCatalogResources,
  fetchCatalogTemplates,
  fetchCatalogTemplateTree,
} from '../../services/catalogService';
import {
  getLaborTradeLabel,
  LABOR_TRADES,
  type CatalogChapter,
  type CatalogItem,
  type CatalogResource,
  type CatalogResourceType,
  type CatalogSubChapter,
  type CatalogTemplateSummary,
  type CatalogTemplateTree,
} from '../../types/catalog';
import { CatalogItemModal } from './CatalogItemModal';
import { ChapterModal } from './ChapterModal';
import { ImportExportModal } from './ImportExportModal';
import { ResourceModal } from './ResourceModal';
import { SubChapterModal } from './SubChapterModal';
import styles from './CatalogModule.module.css';

export type CatalogSubView = 'presets' | 'resources';

interface CatalogModuleProps {
  canEditGlobal: boolean;
  defaultWriteScope: 'global' | 'tenant';
  activeSubView?: CatalogSubView;
  onSubViewChange?: (view: CatalogSubView) => void;
  openNewResourceNonce?: number;
  openImportExportNonce?: number;
  showLocalActions?: boolean;
  onNotify: (code: string, message: string) => void;
}

export function CatalogModule({
  canEditGlobal,
  defaultWriteScope,
  activeSubView,
  onSubViewChange,
  openNewResourceNonce = 0,
  openImportExportNonce = 0,
  showLocalActions = true,
  onNotify,
}: CatalogModuleProps) {
  const [internalSubView, setInternalSubView] = useState<CatalogSubView>('presets');
  const subView = activeSubView ?? internalSubView;
  const setSubView = onSubViewChange ?? setInternalSubView;

  const [templates, setTemplates] = useState<CatalogTemplateSummary[]>([]);
  const [selectedTemplateId, setSelectedTemplateId] = useState<string | null>(null);
  const [tree, setTree] = useState<CatalogTemplateTree | null>(null);
  const [resources, setResources] = useState<CatalogResource[]>([]);

  const [searchQuery, setSearchQuery] = useState('');
  const [laborTradeFilter, setLaborTradeFilter] = useState('');
  const [resourceTypeFilter, setResourceTypeFilter] = useState<CatalogResourceType | ''>('');
  const [expandedChapters, setExpandedChapters] = useState<Record<string, boolean>>({});
  const [expandedSubChapters, setExpandedSubChapters] = useState<Record<string, boolean>>({});

  const [loading, setLoading] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const [chapterModalState, setChapterModalState] = useState<{
    open: boolean;
    editing: CatalogChapter | null;
  }>({ open: false, editing: null });

  const [subChapterModalState, setSubChapterModalState] = useState<{
    parent: CatalogChapter | null;
    editing: CatalogSubChapter | null;
  }>({ parent: null, editing: null });

  const [itemModalState, setItemModalState] = useState<{
    parent: CatalogSubChapter | null;
    editing: CatalogItem | null;
  }>({ parent: null, editing: null });

  const [resourceModalState, setResourceModalState] = useState<{
    open: boolean;
    editing: CatalogResource | null;
  }>({ open: false, editing: null });

  const [importModalOpen, setImportModalOpen] = useState(false);

  const loadBaseCatalog = useCallback(async () => {
    setLoading(true);
    setErrorMessage(null);
    try {
      const [templateList, resourceList] = await Promise.all([
        fetchCatalogTemplates(),
        fetchCatalogResources({
          type: resourceTypeFilter || undefined,
          search: searchQuery || undefined,
        }),
      ]);
      setTemplates(templateList);
      setResources(resourceList);

      setSelectedTemplateId((prev) => {
        if (prev && templateList.some((t) => t.id === prev)) {
          return prev;
        }
        return templateList[0]?.id ?? null;
      });
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError ? error.message : 'No fue posible cargar la Biblioteca Maestra.',
      );
    } finally {
      setLoading(false);
    }
  }, [resourceTypeFilter, searchQuery]);

  const loadSelectedTree = useCallback(async () => {
    if (!selectedTemplateId) {
      setTree(null);
      return;
    }

    try {
      const loadedTree = await fetchCatalogTemplateTree(selectedTemplateId, searchQuery);
      setTree(loadedTree);
      if (loadedTree.chapters.length > 0) {
        const firstChapter = loadedTree.chapters[0];
        setExpandedChapters((prev) =>
          Object.keys(prev).length === 0 ? { [firstChapter.id]: true } : prev,
        );
        if (firstChapter.subChapters.length > 0) {
          const firstSub = firstChapter.subChapters[0];
          setExpandedSubChapters((prev) =>
            Object.keys(prev).length === 0 ? { [firstSub.id]: true } : prev,
          );
        }
      }
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError ? error.message : 'Error al cargar la jerarquía de la plantilla.',
      );
    }
  }, [selectedTemplateId, searchQuery]);

  useEffect(() => {
    void loadBaseCatalog();
  }, [loadBaseCatalog]);

  useEffect(() => {
    void loadSelectedTree();
  }, [loadSelectedTree]);

  useNonceTrigger(openNewResourceNonce, true, () =>
    setResourceModalState({ open: true, editing: null }),
  );
  useNonceTrigger(openImportExportNonce, true, () => setImportModalOpen(true));

  const canEditCurrentTree = tree ? (tree.scope === 'global' ? canEditGlobal : true) : false;

  const visibleChapters = useMemo<CatalogChapter[]>(() => {
    if (!tree) {
      return [];
    }
    const trade = laborTradeFilter.trim().toUpperCase();
    if (!trade) {
      return tree.chapters;
    }

    return tree.chapters
      .map((chapter) => ({
        ...chapter,
        subChapters: chapter.subChapters
          .map((sub) => ({
            ...sub,
            items: sub.items.filter(
              (item) => (item.laborTrade ?? 'ALBANILERIA').toUpperCase() === trade,
            ),
          }))
          .filter((sub) => sub.items.length > 0),
      }))
      .filter((chapter) => chapter.subChapters.length > 0);
  }, [tree, laborTradeFilter]);

  const toggleChapter = (chapterId: string) => {
    setExpandedChapters((prev) => ({ ...prev, [chapterId]: !prev[chapterId] }));
  };

  const toggleSubChapter = (subId: string) => {
    setExpandedSubChapters((prev) => ({ ...prev, [subId]: !prev[subId] }));
  };

  const refreshAll = async (code: string, message: string) => {
    onNotify(code, message);
    await Promise.all([loadBaseCatalog(), loadSelectedTree()]);
  };

  return (
    <div className={styles.container}>
      <ProjectContextBar
        ariaLabel="Filtros de biblioteca maestra"
        left={
          <SegmentedControl
            ariaLabel="Vista de biblioteca maestra"
            value={subView}
            onChange={setSubView}
            options={[
              { value: 'presets', label: `Presets y Jerarquía (${templates.length})` },
              { value: 'resources', label: `Maestro de Insumos (${resources.length})` },
            ]}
          />
        }
        right={
          <div className={styles.searchGroup}>
            <div className={styles.searchWrap}>
              <TechnicalInput
                type="search"
                aria-label="Buscar en biblioteca maestra"
                value={searchQuery}
                onChange={(e) => setSearchQuery(e.target.value)}
                placeholder="Buscar código (R01, MAT-0001) o nombre..."
              />
            </div>

            {subView === 'presets' ? (
              <div className={styles.typeWrap}>
                <TechnicalSelect
                  aria-label="Filtrar por gremio"
                  value={laborTradeFilter}
                  onChange={(e) => setLaborTradeFilter(e.target.value)}
                >
                  <option value="">Todos los gremios</option>
                  {LABOR_TRADES.map((trade) => (
                    <option key={trade.code} value={trade.code}>
                      {trade.label}
                    </option>
                  ))}
                </TechnicalSelect>
              </div>
            ) : (
              <div className={styles.typeWrap}>
                <TechnicalSelect
                  aria-label="Filtrar por tipo de insumo"
                  value={resourceTypeFilter}
                  onChange={(e) => setResourceTypeFilter(e.target.value as CatalogResourceType | '')}
                >
                  <option value="">Todos los tipos</option>
                  <option value="Material">Materiales (MAT)</option>
                  <option value="Labor">Mano de Obra (MO)</option>
                  <option value="Equipment">Equipos (EQ)</option>
                  <option value="Subcontract">Subcontratos (SC)</option>
                </TechnicalSelect>
              </div>
            )}

            {showLocalActions ? (
              <>
                <TechnicalButton
                  variant="secondary"
                  size="md"
                  onClick={() => setResourceModalState({ open: true, editing: null })}
                >
                  Nuevo insumo
                </TechnicalButton>
                <TechnicalButton
                  variant="secondary"
                  size="md"
                  onClick={() => setImportModalOpen(true)}
                >
                  Importar / Exportar JSON-SQL
                </TechnicalButton>
              </>
            ) : null}
          </div>
        }
      />

      {errorMessage ? (
        <div className={styles.errorBox} role="alert">
          {errorMessage}
        </div>
      ) : null}

      {subView === 'presets' ? (
        <>
          <div className={styles.presetGrid} role="listbox" aria-label="Selector de tipología de obra">
            {templates.map((preset) => {
              const isSelected = preset.id === selectedTemplateId;
              return (
                <button
                  key={preset.id}
                  type="button"
                  role="option"
                  aria-selected={isSelected}
                  className={`${styles.presetCard} ${isSelected ? styles.presetCardActive : ''}`}
                  onClick={() => {
                    setSelectedTemplateId(preset.id);
                    setExpandedChapters({});
                    setExpandedSubChapters({});
                  }}
                >
                  <div className={styles.presetTop}>
                    <span className={styles.presetCode}>{preset.code}</span>
                    <span className={styles.presetCount}>
                      {preset.chapterCount} RUB · {preset.itemCount} ÍTEMS
                    </span>
                  </div>
                  <span className={styles.presetName}>{preset.name}</span>
                </button>
              );
            })}
          </div>

          {tree ? (
            <TechnicalCard
              code={tree.code}
              title={tree.name}
              headerRight={
                <StatusBadge
                  label={tree.scope === 'global' ? 'BIBLIOTECA GLOBAL' : 'CATÁLOGO ESTUDIO'}
                  variant={tree.scope === 'global' ? 'solid' : 'outline'}
                />
              }
              actions={
                canEditCurrentTree ? (
                  <TechnicalButton
                    variant="secondary"
                    size="sm"
                    onClick={() => setChapterModalState({ open: true, editing: null })}
                  >
                    Nuevo rubro
                  </TechnicalButton>
                ) : undefined
              }
            >
              {visibleChapters.length === 0 ? (
                <div className={styles.emptyState}>
                  Sin rubros que coincidan con el criterio de búsqueda o gremio seleccionado.
                </div>
              ) : (
                <div className={styles.hierarchyList}>
                  {visibleChapters.map((chapter) => {
                    const chapterOpen = Boolean(laborTradeFilter) || Boolean(expandedChapters[chapter.id]);
                    return (
                      <section key={chapter.id} className={styles.chapterCard}>
                        <div className={styles.chapterHeader}>
                          <TechnicalButton
                            variant="ghost"
                            size="sm"
                            aria-expanded={chapterOpen}
                            onClick={() => toggleChapter(chapter.id)}
                          >
                            <span className={styles.mono}>{chapterOpen ? '[-]' : '[+]'}</span>
                            <span className={styles.codeLabel}>{chapter.code}</span>
                            <span>{chapter.name}</span>
                          </TechnicalButton>
                          <div className={styles.rowActions}>
                            <StatusBadge
                              label={`${chapter.subChapters.length} SUB`}
                              variant="outline"
                            />
                            {canEditCurrentTree ? (
                              <>
                                <TechnicalButton
                                  variant="secondary"
                                  size="sm"
                                  onClick={() =>
                                    setChapterModalState({ open: true, editing: chapter })
                                  }
                                >
                                  Editar rubro
                                </TechnicalButton>
                                <TechnicalButton
                                  variant="secondary"
                                  size="sm"
                                  onClick={() =>
                                    setSubChapterModalState({ parent: chapter, editing: null })
                                  }
                                >
                                  + Subrubro
                                </TechnicalButton>
                              </>
                            ) : null}
                          </div>
                        </div>

                        {chapterOpen ? (
                          <div className={styles.nestedBlock}>
                            {chapter.subChapters.map((sub) => {
                              const subOpen = Boolean(laborTradeFilter) || Boolean(expandedSubChapters[sub.id]);
                              return (
                                <div key={sub.id} className={styles.subChapterCard}>
                                  <div className={styles.subChapterHeader}>
                                    <TechnicalButton
                                      variant="ghost"
                                      size="sm"
                                      aria-expanded={subOpen}
                                      onClick={() => toggleSubChapter(sub.id)}
                                    >
                                      <span className={styles.mono}>{subOpen ? '[-]' : '[+]'}</span>
                                      <span className={styles.codeLabel}>{sub.code}</span>
                                      <span>{sub.name}</span>
                                    </TechnicalButton>
                                    <div className={styles.rowActions}>
                                      <StatusBadge
                                        label={`${sub.items.length} ÍTEMS`}
                                        variant="subtle"
                                      />
                                      {canEditCurrentTree ? (
                                        <>
                                          <TechnicalButton
                                            variant="secondary"
                                            size="sm"
                                            onClick={() =>
                                              setSubChapterModalState({
                                                parent: chapter,
                                                editing: sub,
                                              })
                                            }
                                          >
                                            Editar
                                          </TechnicalButton>
                                          <TechnicalButton
                                            variant="secondary"
                                            size="sm"
                                            onClick={() =>
                                              setItemModalState({ parent: sub, editing: null })
                                            }
                                          >
                                            + Ítem
                                          </TechnicalButton>
                                        </>
                                      ) : null}
                                    </div>
                                  </div>

                                  {subOpen ? (
                                    <div className={styles.nestedBlock}>
                                      {sub.items.map((item) => {
                                        const totalDirect = item.resources.reduce(
                                          (acc, line) => acc + line.directCost,
                                          0,
                                        );
                                        const stdHours = item.standardLaborHoursPerUnit ?? 0;
                                        const factor = item.laborConditioningFactor ?? 1;
                                        const effectiveHours =
                                          item.effectiveLaborHoursPerUnit ?? stdHours * factor;
                                        return (
                                          <article key={item.id} className={styles.itemCard}>
                                            <div className={styles.itemHeader}>
                                              <div className={styles.itemTitle}>
                                                <span className={styles.codeLabel}>{item.code}</span>
                                                <strong>{item.name}</strong>
                                                <span className={styles.mono}>({item.unit})</span>
                                              </div>
                                              <div className={styles.rowActions}>
                                                {item.resources.length === 0 ? (
                                                  <StatusBadge label="SIN PRECIO" variant="outline" />
                                                ) : (
                                                  <StatusBadge
                                                    label={`APU ${formatNumber(totalDirect)}`}
                                                    variant="solid"
                                                  />
                                                )}
                                                {canEditCurrentTree ? (
                                                  <TechnicalButton
                                                    variant="secondary"
                                                    size="sm"
                                                    onClick={() =>
                                                      setItemModalState({
                                                        parent: sub,
                                                        editing: item,
                                                      })
                                                    }
                                                  >
                                                    Editar / APU
                                                  </TechnicalButton>
                                                ) : null}
                                              </div>
                                            </div>

                                            <div className={styles.laborMetaRow}>
                                              <span>
                                                <strong>Gremio:</strong>{' '}
                                                {getLaborTradeLabel(item.laborTrade)}
                                              </span>
                                              {item.crewComposition ? (
                                                <span>
                                                  <strong>Cuadrilla:</strong> {item.crewComposition}
                                                </span>
                                              ) : null}
                                              {effectiveHours > 0 ? (
                                                <span className={styles.mono}>
                                                  <strong>Rend. MO:</strong>{' '}
                                                  {formatNumber(effectiveHours)} hs/{item.unit} (
                                                  {formatNumber(stdHours)} × {formatNumber(factor)})
                                                </span>
                                              ) : null}
                                            </div>

                                            {item.technicalDescription ? (
                                              <p className={styles.itemDescription}>
                                                {item.technicalDescription}
                                              </p>
                                            ) : null}

                                            {item.resources.length > 0 ? (
                                              <div className={styles.apuList}>
                                                {item.resources.map((line) => (
                                                  <div key={line.id} className={styles.apuItem}>
                                                    <span>
                                                      <span className={styles.mono}>
                                                        {line.resourceCode}
                                                      </span>{' '}
                                                      · {line.resourceName} ({line.resourceUnit})
                                                    </span>
                                                    <span className={styles.mono}>
                                                      Cons: {formatNumber(line.yield, 4)} · Desp:{' '}
                                                      {formatPercent(line.wastePercentage)} · PU:{' '}
                                                      {formatMoney(line.unitPrice, line.currencyCode)} · CD:{' '}
                                                      {formatNumber(line.directCost)}
                                                    </span>
                                                  </div>
                                                ))}
                                              </div>
                                            ) : null}
                                          </article>
                                        );
                                      })}
                                    </div>
                                  ) : null}
                                </div>
                              );
                            })}
                          </div>
                        ) : null}
                      </section>
                    );
                  })}
                </div>
              )}
            </TechnicalCard>
          ) : loading ? (
            <div className={styles.emptyState}>Cargando Biblioteca Maestra...</div>
          ) : null}
        </>
      ) : (
        <div className={styles.resourcesGrid}>
          {resources.length === 0 ? (
            <div className={styles.emptyState}>No se encontraron insumos.</div>
          ) : (
            resources.map((res) => {
              const editable = res.scope === 'global' ? canEditGlobal : true;
              return (
                <TechnicalCard
                  key={res.id}
                  code={res.code}
                  title={res.name}
                  headerRight={
                    <StatusBadge
                      label={res.scope === 'global' ? 'GLOBAL' : 'ESTUDIO'}
                      variant={res.scope === 'global' ? 'solid' : 'outline'}
                    />
                  }
                  actions={
                    editable ? (
                      <TechnicalButton
                        variant="secondary"
                        size="sm"
                        onClick={() => setResourceModalState({ open: true, editing: res })}
                      >
                        Editar insumo
                      </TechnicalButton>
                    ) : undefined
                  }
                >
                  <div className={styles.resourceMetaGrid}>
                    <DataField
                      label="Precio Unitario"
                      value={formatMoney(res.unitPrice, res.currencyCode, 4)}
                      mono
                    />
                    <DataField label="Unidad / Tipo" value={`${res.unit} · ${res.type}`} mono />
                    <DataField label="Vigencia" value={res.effectiveDate} mono />
                  </div>
                </TechnicalCard>
              );
            })
          )}
        </div>
      )}

      {chapterModalState.open && tree ? (
        <ChapterModal
          templateId={tree.id}
          editingChapter={chapterModalState.editing}
          nextSortOrder={tree.chapters.length + 1}
          onClose={() => setChapterModalState({ open: false, editing: null })}
          onSaved={(msg) => {
            setChapterModalState({ open: false, editing: null });
            void refreshAll('CAT-RUB', msg);
          }}
        />
      ) : null}

      {subChapterModalState.parent ? (
        <SubChapterModal
          parentChapter={subChapterModalState.parent}
          editingSubChapter={subChapterModalState.editing}
          onClose={() => setSubChapterModalState({ parent: null, editing: null })}
          onSaved={(msg) => {
            setSubChapterModalState({ parent: null, editing: null });
            void refreshAll('CAT-SUB', msg);
          }}
        />
      ) : null}

      {itemModalState.parent ? (
        <CatalogItemModal
          parentSubChapter={itemModalState.parent}
          editingItem={itemModalState.editing}
          availableResources={resources}
          onClose={() => setItemModalState({ parent: null, editing: null })}
          onSaved={(msg) => {
            setItemModalState({ parent: null, editing: null });
            void refreshAll('CAT-ITM', msg);
          }}
        />
      ) : null}

      {resourceModalState.open ? (
        <ResourceModal
          scope={defaultWriteScope}
          editingResource={resourceModalState.editing}
          onClose={() => setResourceModalState({ open: false, editing: null })}
          onSaved={(msg) => {
            setResourceModalState({ open: false, editing: null });
            void refreshAll('CAT-INS', msg);
          }}
        />
      ) : null}

      {importModalOpen ? (
        <ImportExportModal
          scope={defaultWriteScope}
          onClose={() => setImportModalOpen(false)}
          onApplied={(msg) => {
            setImportModalOpen(false);
            void refreshAll('CAT-IMP', msg);
          }}
        />
      ) : null}
    </div>
  );
}
