import { useCallback, useEffect, useMemo, useState } from 'react';
import { DataField } from '../../components/ui/DataField';
import { FormField } from '../../components/ui/FormField';
import { KpiCard } from '../../components/ui/KpiCard';
import { ProjectContextBar } from '../../components/ui/ProjectContextBar';
import { SegmentedControl } from '../../components/ui/SegmentedControl';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCard } from '../../components/ui/TechnicalCard';
import { TechnicalInput } from '../../components/ui/TechnicalInput';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import { fetchResourceExplosion } from '../../services/procurementService';
import { fetchProjectDetail, fetchProjects } from '../../services/projectService';
import type { ResourceExplosion } from '../../types/procurement';
import type { BudgetVersionSummary, ProjectSummary } from '../../types/projects';
import { formatMoney, formatNumber, formatPercent } from '../../utils/formatters';
import styles from './Procurement.module.css';

interface ResourceExplosionViewProps {
  initialProjectId?: string | null;
  initialVersionId?: string | null;
}

type TypeFilter = 'ALL' | 'MAT' | 'MO' | 'EQ' | 'SC';

const FILTER_OPTIONS: { value: TypeFilter; label: string }[] = [
  { value: 'ALL', label: 'Todos' },
  { value: 'MAT', label: 'Materiales (MAT)' },
  { value: 'MO', label: 'Mano de Obra (MO)' },
  { value: 'EQ', label: 'Equipos (EQ)' },
  { value: 'SC', label: 'Subcontratos (SC)' },
];

export function ResourceExplosionView({
  initialProjectId = null,
  initialVersionId = null,
}: ResourceExplosionViewProps) {
  const [projects, setProjects] = useState<ProjectSummary[]>([]);
  const [selectedProjectId, setSelectedProjectId] = useState<string>(initialProjectId ?? '');
  const [versions, setVersions] = useState<BudgetVersionSummary[]>([]);
  const [selectedVersionId, setSelectedVersionId] = useState<string>(initialVersionId ?? '');
  const [typeFilter, setTypeFilter] = useState<TypeFilter>('ALL');
  const [search, setSearch] = useState('');
  const [explosion, setExplosion] = useState<ResourceExplosion | null>(null);
  const [expandedCodes, setExpandedCodes] = useState<Record<string, boolean>>({});
  const [error, setError] = useState<string | null>(null);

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
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al cargar proyectos.');
    }
  }, []);

  const loadVersions = useCallback(async (projectId: string, preferredVersionId?: string) => {
    if (!projectId) {
      setVersions([]);
      setSelectedVersionId('');
      setExplosion(null);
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
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Error al cargar versiones.');
    }
  }, []);

  const loadExplosion = useCallback(
    async (projectId: string, versionId: string, filter: TypeFilter) => {
      if (!projectId || !versionId) {
        setExplosion(null);
        return;
      }

      setError(null);
      try {
        const result = await fetchResourceExplosion(projectId, versionId, filter);
        setExplosion(result);
      } catch (err) {
        setError(err instanceof ApiError ? err.message : 'Error al calcular explosión de insumos.');
      }
    },
    [],
  );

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

  useEffect(() => {
    if (selectedProjectId && selectedVersionId) {
      void loadExplosion(selectedProjectId, selectedVersionId, typeFilter);
    }
  }, [selectedProjectId, selectedVersionId, typeFilter, loadExplosion]);

  const filteredResources = useMemo(() => {
    if (!explosion) {
      return [];
    }
    const term = search.trim().toLowerCase();
    if (!term) {
      return explosion.resources;
    }
    return explosion.resources.filter(
      (r) =>
        r.resourceCode.toLowerCase().includes(term) ||
        r.resourceName.toLowerCase().includes(term),
    );
  }, [explosion, search]);

  return (
    <div className={styles.container}>
      {error ? (
        <div className={styles.errorBox} role="alert">
          {error}
        </div>
      ) : null}

      <ProjectContextBar
        ariaLabel="Selector de proyecto y búsqueda en explosión"
        left={
          <>
            <FormField label="Proyecto" htmlFor="exp-project" className={styles.selectWrap}>
              <TechnicalSelect
                id="exp-project"
                value={selectedProjectId}
                onChange={(e) => {
                  setSelectedProjectId(e.target.value);
                  setSelectedVersionId('');
                }}
              >
                {projects.length === 0 ? (
                  <option value="">Sin proyectos</option>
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
              <FormField label="Versión" htmlFor="exp-version" className={styles.versionWrap}>
                <TechnicalSelect
                  id="exp-version"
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
          </>
        }
        right={
          <div className={styles.searchWrap}>
            <TechnicalInput
              type="search"
              placeholder="Buscar código o insumo..."
              aria-label="Buscar insumo en explosión"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
          </div>
        }
      />

      {explosion ? (
        <>
          <div className={styles.summaryGrid} aria-label="Resumen de explosión por categoría">
            <KpiCard
              label="Total Materiales"
              value={formatMoney(explosion.materialsTotalBase, explosion.baseCurrencyCode)}
              secondary={formatMoney(explosion.materialsTotalSecondary, explosion.secondaryCurrencyCode)}
            />
            <KpiCard
              label="Total Mano de Obra"
              value={formatMoney(explosion.laborTotalBase, explosion.baseCurrencyCode)}
              secondary={`${formatNumber(explosion.laborTotalQuantity)} u/hh acumuladas`}
            />
            <KpiCard
              label="Total Equipos"
              value={formatMoney(explosion.equipmentTotalBase, explosion.baseCurrencyCode)}
              secondary={formatMoney(explosion.equipmentTotalSecondary, explosion.secondaryCurrencyCode)}
            />
            <KpiCard
              label="Total Subcontratos"
              value={formatMoney(explosion.subcontractTotalBase, explosion.baseCurrencyCode)}
              secondary={`Cuadratura directa: ${formatMoney(explosion.projectDirectTotalBase, explosion.baseCurrencyCode)}`}
            />
          </div>

          <ProjectContextBar
            ariaLabel="Filtro por categoría de insumo"
            left={
              <SegmentedControl
                ariaLabel="Filtro por tipo de insumo"
                value={typeFilter}
                onChange={setTypeFilter}
                options={FILTER_OPTIONS}
              />
            }
            right={
              <StatusBadge
                label={`${filteredResources.length} INSUMOS · ORDEN PARETO ABC`}
                variant="outline"
              />
            }
          />

          <div className={styles.cardList}>
            {filteredResources.length === 0 ? (
              <p className={styles.meta}>No se encontraron insumos para el filtro seleccionado.</p>
            ) : (
              filteredResources.map((res) => {
                const isExpanded = Boolean(expandedCodes[res.resourceCode]);
                return (
                  <TechnicalCard
                    key={res.resourceCode}
                    code={res.resourceCode}
                    title={`${res.resourceName} (${res.unit})`}
                    headerRight={
                      <div className={styles.group}>
                        <StatusBadge
                          label={`CLASE ${res.abcClass}`}
                          variant={res.abcClass === 'A' ? 'solid' : 'outline'}
                        />
                        <StatusBadge
                          label={`INC ${formatPercent(res.incidencePercent)}`}
                          variant="outline"
                        />
                      </div>
                    }
                    actions={
                      <TechnicalButton
                        variant="secondary"
                        size="sm"
                        onClick={() =>
                          setExpandedCodes((prev) => ({
                            ...prev,
                            [res.resourceCode]: !prev[res.resourceCode],
                          }))
                        }
                      >
                        {isExpanded
                          ? `Ocultar trazabilidad (${res.participations.length})`
                          : `Ver trazabilidad (${res.participations.length} ítems)`}
                      </TechnicalButton>
                    }
                  >
                    <div className={styles.metricsRow}>
                      <DataField
                        label="Cantidad Neta"
                        value={`${formatNumber(res.netQuantity, 4)} ${res.unit}`}
                        mono
                      />
                      <DataField
                        label="Desperdicio Teórico"
                        value={`${formatNumber(res.wasteQuantity, 4)} ${res.unit}`}
                        mono
                      />
                      <DataField
                        label="Total a Solicitar (Bruto)"
                        value={`${formatNumber(res.grossQuantity, 4)} ${res.unit}`}
                        mono
                      />
                      <DataField
                        label={`Total (${explosion.baseCurrencyCode})`}
                        value={formatMoney(res.totalCostBase, explosion.baseCurrencyCode)}
                        mono
                      />
                      <DataField
                        label={`Total (${explosion.secondaryCurrencyCode})`}
                        value={formatMoney(res.totalCostSecondary, explosion.secondaryCurrencyCode)}
                        mono
                      />
                    </div>

                    {isExpanded ? (
                      <div className={styles.traceList}>
                        {res.participations.map((p) => (
                          <div key={`${res.resourceCode}-${p.itemId}`} className={styles.traceRow}>
                            <span className={styles.mono}>
                              <strong>{p.itemCode}</strong> · {p.itemName} (Cómputo:{' '}
                              {formatNumber(p.itemTakeoffQuantity)} {p.itemUnit})
                            </span>
                            <span className={styles.mono}>
                              Neto: {formatNumber(p.netQuantity, 4)} · Desp.:{' '}
                              {formatNumber(p.wasteQuantity, 4)} · Bruto:{' '}
                              {formatNumber(p.grossQuantity, 4)} {res.unit} ·{' '}
                              <strong>{formatMoney(p.costBase, explosion.baseCurrencyCode)}</strong>
                            </span>
                          </div>
                        ))}
                      </div>
                    ) : null}
                  </TechnicalCard>
                );
              })
            )}
          </div>
        </>
      ) : null}
    </div>
  );
}
