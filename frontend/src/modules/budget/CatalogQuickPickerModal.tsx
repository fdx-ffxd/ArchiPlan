import { useCallback, useEffect, useMemo, useState } from 'react';
import { FormField } from '../../components/ui/FormField';
import { NumericInput } from '../../components/ui/NumericInput';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCheckbox } from '../../components/ui/TechnicalCheckbox';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalModal } from '../../components/ui/TechnicalModal';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import { importFromCatalog } from '../../services/budgetService';
import { fetchCatalogTemplates, fetchCatalogTemplateTree } from '../../services/catalogService';
import type { ImportFromCatalogResult } from '../../types/budget';
import {
  getLaborTradeLabel,
  LABOR_TRADES,
  type CatalogChapter,
  type CatalogItem,
  type CatalogSubChapter,
  type CatalogTemplateSummary,
  type CatalogTemplateTree,
} from '../../types/catalog';
import { formatNumber } from '../../utils/formatters';
import styles from './CatalogQuickPickerModal.module.css';

interface CatalogQuickPickerModalProps {
  projectId: string;
  versionId: string;
  versionCode: string;
  onClose: () => void;
  onImported: (result: ImportFromCatalogResult) => void;
}

export function CatalogQuickPickerModal({
  projectId,
  versionId,
  versionCode,
  onClose,
  onImported,
}: CatalogQuickPickerModalProps) {
  const [templates, setTemplates] = useState<CatalogTemplateSummary[]>([]);
  const [selectedTemplateId, setSelectedTemplateId] = useState<string>('');
  const [treesByTemplateId, setTreesByTemplateId] = useState<Record<string, CatalogTemplateTree>>(
    {},
  );
  const [tradeFilter, setTradeFilter] = useState<string>('');
  const [searchQuery, setSearchQuery] = useState<string>('');
  const [expandedChapters, setExpandedChapters] = useState<Record<string, boolean>>({});

  const [selectedItemIds, setSelectedItemIds] = useState<Record<string, boolean>>({});
  const [quantitiesByItemId, setQuantitiesByItemId] = useState<Record<string, string>>({});

  const [loading, setLoading] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    void fetchCatalogTemplates()
      .then((list) => {
        if (cancelled) {
          return;
        }
        setTemplates(list);
        if (list.length > 0) {
          setSelectedTemplateId(list[0].id);
        }
      })
      .catch((error) => {
        if (!cancelled) {
          setErrorMessage(
            error instanceof ApiError
              ? error.message
              : 'No fue posible cargar las tipologías del catálogo.',
          );
        }
      })
      .finally(() => {
        if (!cancelled) {
          setLoading(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, []);

  const ensureTreeLoaded = useCallback(
    async (templateId: string) => {
      if (!templateId || treesByTemplateId[templateId]) {
        return;
      }

      setLoading(true);
      setErrorMessage(null);
      try {
        const tree = await fetchCatalogTemplateTree(templateId);
        setTreesByTemplateId((prev) => ({ ...prev, [templateId]: tree }));
        if (tree.chapters.length > 0) {
          setExpandedChapters((prev) => ({ ...prev, [tree.chapters[0].id]: true }));
        }
      } catch (error) {
        setErrorMessage(
          error instanceof ApiError
            ? error.message
            : 'No fue posible cargar la estructura de la tipología seleccionada.',
        );
      } finally {
        setLoading(false);
      }
    },
    [treesByTemplateId],
  );

  useEffect(() => {
    if (selectedTemplateId) {
      void ensureTreeLoaded(selectedTemplateId);
    }
  }, [selectedTemplateId, ensureTreeLoaded]);

  const activeTree = selectedTemplateId ? treesByTemplateId[selectedTemplateId] ?? null : null;

  const filteredChapters = useMemo<CatalogChapter[]>(() => {
    if (!activeTree) {
      return [];
    }

    const query = searchQuery.trim().toLowerCase();
    const trade = tradeFilter.trim().toUpperCase();

    return activeTree.chapters
      .map((chapter) => {
        const chapterMatchesQuery =
          !query ||
          chapter.code.toLowerCase().includes(query) ||
          chapter.name.toLowerCase().includes(query);

        const nextSubs: CatalogSubChapter[] = chapter.subChapters
          .map((sub) => {
            const subMatchesQuery =
              chapterMatchesQuery ||
              sub.code.toLowerCase().includes(query) ||
              sub.name.toLowerCase().includes(query);

            const nextItems: CatalogItem[] = sub.items.filter((item) => {
              const itemTrade = (item.laborTrade ?? 'ALBANILERIA').toUpperCase();
              if (trade && itemTrade !== trade) {
                return false;
              }
              if (!query || subMatchesQuery) {
                return true;
              }
              return (
                item.code.toLowerCase().includes(query) ||
                item.name.toLowerCase().includes(query) ||
                (item.sourceReferenceCode ?? '').toLowerCase().includes(query) ||
                (item.crewComposition ?? '').toLowerCase().includes(query) ||
                getLaborTradeLabel(item.laborTrade).toLowerCase().includes(query)
              );
            });

            return { ...sub, items: nextItems };
          })
          .filter((sub) => sub.items.length > 0);

        return { ...chapter, subChapters: nextSubs };
      })
      .filter((ch) => ch.subChapters.length > 0);
  }, [activeTree, searchQuery, tradeFilter]);

  const hasActiveFilter = Boolean(searchQuery.trim() || tradeFilter.trim());

  const selectedCount = useMemo(
    () => Object.values(selectedItemIds).filter(Boolean).length,
    [selectedItemIds],
  );

  const setItemsSelection = (itemIds: string[], checked: boolean) => {
    setSelectedItemIds((prev) => {
      const next = { ...prev };
      for (const id of itemIds) {
        if (checked) {
          next[id] = true;
        } else {
          delete next[id];
        }
      }
      return next;
    });
  };

  const handleQuantityChange = (itemId: string, rawValue: string) => {
    setQuantitiesByItemId((prev) => ({ ...prev, [itemId]: rawValue }));
    const parsed = Number(rawValue);
    if (rawValue.trim() !== '' && Number.isFinite(parsed) && parsed > 0) {
      setSelectedItemIds((prev) => (prev[itemId] ? prev : { ...prev, [itemId]: true }));
    }
  };

  const handleClearSelection = () => {
    setSelectedItemIds({});
    setQuantitiesByItemId({});
  };

  const handleImport = async () => {
    const selectedIds = Object.keys(selectedItemIds).filter((id) => selectedItemIds[id]);
    if (selectedIds.length === 0) {
      return;
    }

    setErrorMessage(null);
    const fullChapterIds: string[] = [];
    const coveredByChapter = new Set<string>();
    const itemSelections: { catalogItemId: string; initialQuantity: number }[] = [];

    for (const tree of Object.values(treesByTemplateId)) {
      for (const chapter of tree.chapters) {
        const chapterItems = chapter.subChapters.flatMap((s) => s.items);
        if (chapterItems.length > 0 && chapterItems.every((i) => selectedItemIds[i.id])) {
          fullChapterIds.push(chapter.id);
          for (const item of chapterItems) {
            coveredByChapter.add(item.id);
            const rawQty = quantitiesByItemId[item.id]?.trim() ?? '';
            if (rawQty !== '') {
              const parsed = Number(rawQty);
              if (!Number.isFinite(parsed) || parsed < 0) {
                setErrorMessage(`Cantidad inválida en ítem ${item.code}.`);
                return;
              }
              itemSelections.push({ catalogItemId: item.id, initialQuantity: parsed });
            }
          }
        }
      }
    }

    for (const id of selectedIds) {
      if (coveredByChapter.has(id)) {
        continue;
      }
      const rawQty = quantitiesByItemId[id]?.trim() ?? '';
      const parsed = rawQty === '' ? 0 : Number(rawQty);
      if (!Number.isFinite(parsed) || parsed < 0) {
        setErrorMessage('Todas las cantidades iniciales deben ser mayores o iguales a cero.');
        return;
      }
      itemSelections.push({ catalogItemId: id, initialQuantity: parsed });
    }

    setSubmitting(true);
    try {
      const result = await importFromCatalog(projectId, versionId, {
        chapterIds: fullChapterIds.length > 0 ? fullChapterIds : null,
        items: itemSelections.length > 0 ? itemSelections : null,
      });
      onImported(result);
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError
          ? error.message
          : 'No fue posible importar los ítems seleccionados al presupuesto.',
      );
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <TechnicalModal
      title={`Agregar desde Catálogo · Versión ${versionCode}`}
      code="CAT-PICKER"
      size="xl"
      onClose={onClose}
      footer={
        <div className={styles.footerBar}>
          <div className={styles.footerLeft}>
            <span className={styles.footerCount} aria-live="polite">
              {selectedCount} {selectedCount === 1 ? 'ítem seleccionado' : 'ítems seleccionados'}
            </span>
            {selectedCount > 0 ? (
              <TechnicalButton variant="ghost" size="sm" onClick={handleClearSelection}>
                Limpiar selección
              </TechnicalButton>
            ) : null}
          </div>
          <div className={styles.footerRight}>
            <TechnicalButton variant="secondary" onClick={onClose} disabled={submitting}>
              Cancelar
            </TechnicalButton>
            <TechnicalButton
              variant="primary"
              disabled={selectedCount === 0 || submitting}
              onClick={() => void handleImport()}
            >
              {submitting ? 'Importando...' : 'Agregar al presupuesto'}
            </TechnicalButton>
          </div>
        </div>
      }
    >
      <div className={styles.container}>
        <div className={styles.filterBar} role="region" aria-label="Filtros del selector de catálogo">
          <FormField label="Tipología constructiva" htmlFor="picker-typology">
            <TechnicalSelect
              id="picker-typology"
              value={selectedTemplateId}
              onChange={(e) => setSelectedTemplateId(e.target.value)}
            >
              {templates.map((tpl) => (
                <option key={tpl.id} value={tpl.id}>
                  {tpl.name} ({tpl.itemCount})
                </option>
              ))}
            </TechnicalSelect>
          </FormField>

          <FormField label="Gremio / Especialidad" htmlFor="picker-trade">
            <TechnicalSelect
              id="picker-trade"
              value={tradeFilter}
              onChange={(e) => setTradeFilter(e.target.value)}
            >
              <option value="">Todos los gremios</option>
              {LABOR_TRADES.map((trade) => (
                <option key={trade.code} value={trade.code}>
                  {trade.label}
                </option>
              ))}
            </TechnicalSelect>
          </FormField>

          <FormField label="Buscar código o descripción" htmlFor="picker-search">
            <TechnicalInput
              id="picker-search"
              type="search"
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
              placeholder="Ej. R01.01.001, mampostería, platea..."
            />
          </FormField>
        </div>

        {errorMessage ? (
          <div className={styles.errorBox} role="alert">
            {errorMessage}
          </div>
        ) : null}

        {loading && !activeTree ? (
          <div className={styles.emptyState}>Cargando catálogo estructural...</div>
        ) : filteredChapters.length === 0 ? (
          <div className={styles.emptyState}>
            No se encontraron rubros ni ítems que coincidan con el filtro aplicado.
          </div>
        ) : (
          <div className={styles.treeViewport}>
            {filteredChapters.map((chapter) => {
              const chapterItemIds = chapter.subChapters.flatMap((s) => s.items.map((i) => i.id));
              const selectedInChapter = chapterItemIds.filter((id) => selectedItemIds[id]).length;
              const allChapterSelected =
                chapterItemIds.length > 0 && selectedInChapter === chapterItemIds.length;
              const someChapterSelected =
                selectedInChapter > 0 && selectedInChapter < chapterItemIds.length;
              const isOpen = hasActiveFilter || Boolean(expandedChapters[chapter.id]);

              return (
                <section key={chapter.id} className={styles.chapterBlock}>
                  <div className={styles.chapterHeader}>
                    <div className={styles.headerLeft}>
                      <TechnicalCheckbox
                        checked={allChapterSelected}
                        indeterminate={someChapterSelected}
                        ariaLabel={`Seleccionar rubro ${chapter.code} ${chapter.name}`}
                        onChange={(checked) => setItemsSelection(chapterItemIds, checked)}
                      />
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
                        <span className={styles.codeText}>{chapter.code}</span>
                        <span>{chapter.name}</span>
                      </TechnicalButton>
                    </div>
                    <div className={styles.headerRight}>
                      <StatusBadge
                        label={`${selectedInChapter}/${chapterItemIds.length} ÍTEMS`}
                        variant={selectedInChapter > 0 ? 'solid' : 'outline'}
                      />
                    </div>
                  </div>

                  {isOpen ? (
                    <div>
                      {chapter.subChapters.map((sub) => {
                        const subItemIds = sub.items.map((i) => i.id);
                        const selectedInSub = subItemIds.filter((id) => selectedItemIds[id]).length;
                        const allSubSelected =
                          subItemIds.length > 0 && selectedInSub === subItemIds.length;
                        const someSubSelected =
                          selectedInSub > 0 && selectedInSub < subItemIds.length;

                        return (
                          <div key={sub.id} className={styles.subChapterBlock}>
                            <div className={styles.subChapterHeader}>
                              <div className={styles.headerLeft}>
                                <TechnicalCheckbox
                                  checked={allSubSelected}
                                  indeterminate={someSubSelected}
                                  ariaLabel={`Seleccionar subrubro ${sub.code} ${sub.name}`}
                                  onChange={(checked) => setItemsSelection(subItemIds, checked)}
                                />
                                <span className={styles.codeText}>{sub.code}</span>
                                <strong>{sub.name}</strong>
                              </div>
                              <StatusBadge label={`${sub.items.length} ÍTEMS`} variant="subtle" />
                            </div>

                            <div className={styles.tableHeader} aria-hidden="true">
                              <span />
                              <span>Código</span>
                              <span>Descripción / Cuadrilla</span>
                              <span>Und.</span>
                              <span>Gremio</span>
                              <span>Rend. MO (hs/u)</span>
                              <span>Cant. inicial</span>
                            </div>

                            {sub.items.map((item) => {
                              const checked = Boolean(selectedItemIds[item.id]);
                              const stdHours = item.standardLaborHoursPerUnit ?? 0;
                              const factor = item.laborConditioningFactor ?? 1;
                              return (
                                <div
                                  key={item.id}
                                  className={`${styles.itemRow} ${checked ? styles.itemRowSelected : ''}`}
                                >
                                  <TechnicalCheckbox
                                    checked={checked}
                                    ariaLabel={`Seleccionar ítem ${item.code} ${item.name}`}
                                    onChange={(next) => setItemsSelection([item.id], next)}
                                  />
                                  <span className={styles.codeText}>{item.code}</span>
                                  <div className={styles.itemNameCell}>
                                    <span className={styles.itemName}>{item.name}</span>
                                    {item.crewComposition ? (
                                      <span className={styles.itemCrew}>
                                        {item.crewComposition}
                                      </span>
                                    ) : null}
                                  </div>
                                  <span className={styles.mono}>{item.unit}</span>
                                  <span className={styles.tradeText}>
                                    {getLaborTradeLabel(item.laborTrade)}
                                  </span>
                                  <span className={styles.mono}>
                                    {formatNumber(stdHours)} × {formatNumber(factor)}
                                  </span>
                                  <NumericInput
                                    id={`picker-qty-${item.id}`}
                                    ariaLabel={`Cantidad inicial ${item.code}`}
                                    value={quantitiesByItemId[item.id] ?? ''}
                                    onChange={(val) => handleQuantityChange(item.id, val)}
                                    maxDecimals={4}
                                    placeholder="0.00"
                                  />
                                </div>
                              );
                            })}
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
      </div>
    </TechnicalModal>
  );
}
