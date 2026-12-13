import { useCallback, useEffect, useState } from 'react';
import { DataField } from '../../components/ui/DataField';
import { ProjectContextBar } from '../../components/ui/ProjectContextBar';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCard } from '../../components/ui/TechnicalCard';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { ApiError } from '../../services/apiClient';
import {
  deleteSupplier,
  deleteSupplierQuote,
  fetchQuoteComparisons,
  fetchSuppliers,
} from '../../services/procurementService';
import { fetchProjectDetail, fetchProjects } from '../../services/projectService';
import type { ResourceQuoteComparison, Supplier } from '../../types/procurement';
import type { BudgetVersionSummary, ProjectSummary } from '../../types/projects';
import { formatMoney } from '../../utils/formatters';
import styles from './Procurement.module.css';
import {
  QuoteComparisonModal,
  SupplierFormModal,
  SupplierQuoteFormModal,
} from './SupplierModals';

interface SuppliersModuleProps {
  initialProjectId?: string | null;
  initialVersionId?: string | null;
  onNotify: (code: string, message: string) => void;
}

export function SuppliersModule({
  initialProjectId = null,
  initialVersionId = null,
  onNotify,
}: SuppliersModuleProps) {
  const [suppliers, setSuppliers] = useState<Supplier[]>([]);
  const [comparisons, setComparisons] = useState<ResourceQuoteComparison[]>([]);
  const [search, setSearch] = useState('');
  const [error, setError] = useState<string | null>(null);

  const [projects, setProjects] = useState<ProjectSummary[]>([]);
  const [selectedProjectId, setSelectedProjectId] = useState<string>(initialProjectId ?? '');
  const [versions, setVersions] = useState<BudgetVersionSummary[]>([]);
  const [selectedVersionId, setSelectedVersionId] = useState<string>(initialVersionId ?? '');

  const [supplierModal, setSupplierModal] = useState<{ open: boolean; editing: Supplier | null }>({
    open: false,
    editing: null,
  });
  const [quoteModalSupplier, setQuoteModalSupplier] = useState<Supplier | null>(null);
  const [comparisonOpen, setComparisonOpen] = useState(false);

  const loadSuppliersAndComparisons = useCallback(async (searchTerm?: string) => {
    setError(null);
    try {
      const [supList, cmpList] = await Promise.all([
        fetchSuppliers(searchTerm),
        fetchQuoteComparisons(),
      ]);
      setSuppliers(supList);
      setComparisons(cmpList);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al cargar proveedores.');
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
    } catch {
      // Optional target project list
    }
  }, []);

  const loadVersions = useCallback(async (projectId: string, preferredVersionId?: string) => {
    if (!projectId) {
      setVersions([]);
      setSelectedVersionId('');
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
    } catch {
      // Ignore if project cannot be loaded
    }
  }, []);

  useEffect(() => {
    void loadSuppliersAndComparisons(search);
  }, [loadSuppliersAndComparisons, search]);

  useEffect(() => {
    void loadProjects();
  }, [loadProjects]);

  useEffect(() => {
    if (selectedProjectId) {
      void loadVersions(
        selectedProjectId,
        selectedProjectId === initialProjectId ? (initialVersionId ?? undefined) : undefined,
      );
    }
  }, [selectedProjectId, initialProjectId, initialVersionId, loadVersions]);

  const handleDeleteSupplier = async (supplier: Supplier) => {
    try {
      await deleteSupplier(supplier.id);
      await loadSuppliersAndComparisons(search);
      onNotify('PROV-DEL', `Proveedor ${supplier.legalName} eliminado.`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al eliminar proveedor.');
    }
  };

  const handleDeleteQuote = async (supplierId: string, quoteId: string) => {
    try {
      await deleteSupplierQuote(supplierId, quoteId);
      await loadSuppliersAndComparisons(search);
      onNotify('COT-DEL', 'Cotización eliminada.');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al eliminar cotización.');
    }
  };

  return (
    <div className={styles.container}>
      {error ? (
        <div className={styles.errorBox} role="alert">
          {error}
        </div>
      ) : null}

      <ProjectContextBar
        ariaLabel="Búsqueda y acciones de proveedores"
        left={
          <div className={styles.searchWrap}>
            <TechnicalInput
              type="search"
              placeholder="Buscar razón social, CUIT o rubro..."
              aria-label="Buscar proveedor"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
          </div>
        }
        right={
          <div className={styles.group}>
            <TechnicalButton
              variant="secondary"
              size="md"
              onClick={() => setComparisonOpen(true)}
            >
              Mejor Precio por Insumo ({comparisons.length})
            </TechnicalButton>
            <TechnicalButton
              variant="primary"
              size="md"
              onClick={() => setSupplierModal({ open: true, editing: null })}
            >
              + Nuevo Proveedor
            </TechnicalButton>
          </div>
        }
      />

      {suppliers.length === 0 ? (
        <p className={styles.meta}>No hay proveedores registrados en el estudio.</p>
      ) : (
        <div className={styles.cardGrid}>
          {suppliers.map((sup) => (
            <TechnicalCard
              key={sup.id}
              code={sup.taxId ?? 'PROV'}
              title={sup.legalName}
              headerRight={
                <StatusBadge label={`${sup.quotes.length} COTIZACIONES`} variant="outline" />
              }
              actions={
                <div className={styles.group}>
                  <TechnicalButton
                    variant="primary"
                    size="sm"
                    onClick={() => setQuoteModalSupplier(sup)}
                  >
                    + Cotización
                  </TechnicalButton>
                  <TechnicalButton
                    variant="secondary"
                    size="sm"
                    onClick={() => setSupplierModal({ open: true, editing: sup })}
                  >
                    Editar
                  </TechnicalButton>
                  <TechnicalButton
                    variant="danger"
                    size="sm"
                    onClick={() => void handleDeleteSupplier(sup)}
                  >
                    Eliminar
                  </TechnicalButton>
                </div>
              }
            >
              <div className={styles.form}>
                <DataField label="Especialidad / Rubro" value={sup.specialty} />
                {sup.contactName || sup.email || sup.phone ? (
                  <DataField
                    label="Contacto"
                    value={[sup.contactName, sup.email, sup.phone].filter(Boolean).join(' · ')}
                  />
                ) : null}

                {sup.quotes.length > 0 ? (
                  <div className={styles.traceList}>
                    {sup.quotes.map((q) => (
                      <div key={q.id} className={styles.quoteRow}>
                        <span className={styles.mono}>
                          <strong>{q.resourceCode}</strong> · {q.resourceName} ·{' '}
                          {formatMoney(q.unitPrice, q.currencyCode)} / {q.unit}
                        </span>
                        <TechnicalButton
                          variant="danger"
                          size="sm"
                          onClick={() => void handleDeleteQuote(sup.id, q.id)}
                        >
                          Quitar
                        </TechnicalButton>
                      </div>
                    ))}
                  </div>
                ) : null}
              </div>
            </TechnicalCard>
          ))}
        </div>
      )}

      {supplierModal.open ? (
        <SupplierFormModal
          editing={supplierModal.editing}
          onClose={() => setSupplierModal({ open: false, editing: null })}
          onSaved={(saved) => {
            setSupplierModal({ open: false, editing: null });
            void loadSuppliersAndComparisons(search);
            onNotify('PROV', `Proveedor ${saved.legalName} guardado.`);
          }}
        />
      ) : null}

      {quoteModalSupplier ? (
        <SupplierQuoteFormModal
          supplier={quoteModalSupplier}
          onClose={() => setQuoteModalSupplier(null)}
          onCreated={(created) => {
            setQuoteModalSupplier(null);
            void loadSuppliersAndComparisons(search);
            onNotify(
              'COT',
              `Cotización registrada para ${created.resourceCode} (${created.currencyCode} ${created.unitPrice}).`,
            );
          }}
        />
      ) : null}

      {comparisonOpen ? (
        <QuoteComparisonModal
          comparisons={comparisons}
          projects={projects}
          versions={versions}
          selectedProjectId={selectedProjectId}
          selectedVersionId={selectedVersionId}
          onSelectProject={(id) => {
            setSelectedProjectId(id);
            setSelectedVersionId('');
          }}
          onSelectVersion={setSelectedVersionId}
          onClose={() => setComparisonOpen(false)}
          onApplied={(result) => {
            setComparisonOpen(false);
            onNotify(
              'COT-APL',
              `Precio de ${result.supplierName} aplicado a ${result.updatedApuLinesCount} APU(s) de ${result.resourceCode}.`,
            );
          }}
        />
      ) : null}
    </div>
  );
}
