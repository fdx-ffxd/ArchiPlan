import { useCallback, useEffect, useState } from 'react';
import { useNonceTrigger } from '../workspace/useNonceTrigger';
import { formatMoney, formatNumber, formatPercent } from '../../utils/formatters';
import { DataField } from '../../components/ui/DataField';
import { FormField } from '../../components/ui/FormField';
import { ProjectContextBar } from '../../components/ui/ProjectContextBar';
import { StatusBadge } from '../../components/ui/StatusBadge';
import { TechnicalButton } from '../../components/ui/TechnicalButton';
import { TechnicalCard } from '../../components/ui/TechnicalCard';
import { TechnicalSelect } from '../../components/ui/TechnicalSelect';
import { ApiError } from '../../services/apiClient';
import {
  createNextBudgetVersion,
  fetchProjectDetail,
  fetchProjects,
} from '../../services/projectService';
import type { ProjectDetail, ProjectSummary } from '../../types/projects';
import { NewProjectModal } from './NewProjectModal';
import { StudioProfileModal } from './StudioProfileModal';
import {
  CreateAdditionalModal,
  FreezeIssueModal,
  SyncPricesModal,
} from './VersionModals';
import styles from './ProjectsModule.module.css';

interface ProjectsModuleProps {
  hasTenantScope: boolean;
  openNewProjectNonce?: number;
  openStudioProfileNonce?: number;
  onOpenBudgetApu?: (projectId: string, versionId: string) => void;
  onNotify: (code: string, message: string) => void;
}

export function ProjectsModule({
  hasTenantScope,
  openNewProjectNonce = 0,
  openStudioProfileNonce = 0,
  onOpenBudgetApu,
  onNotify,
}: ProjectsModuleProps) {
  const [projects, setProjects] = useState<ProjectSummary[]>([]);
  const [selectedProject, setSelectedProject] = useState<ProjectDetail | null>(null);
  const [expandedChapters, setExpandedChapters] = useState<Record<string, boolean>>({});
  const [loading, setLoading] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const [newProjectOpen, setNewProjectOpen] = useState(false);
  const [studioModalOpen, setStudioModalOpen] = useState(false);
  const [freezeModalOpen, setFreezeModalOpen] = useState(false);
  const [additionalModalOpen, setAdditionalModalOpen] = useState(false);
  const [syncModalOpen, setSyncModalOpen] = useState(false);

  const loadProjects = useCallback(async () => {
    setLoading(true);
    setErrorMessage(null);
    try {
      const list = await fetchProjects();
      setProjects(list);
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError ? error.message : 'No fue posible cargar los proyectos.',
      );
    } finally {
      setLoading(false);
    }
  }, []);

  const openProjectDetail = useCallback(async (projectId: string, versionId?: string) => {
    setLoading(true);
    setErrorMessage(null);
    try {
      const detail = await fetchProjectDetail(projectId, versionId);
      setSelectedProject(detail);
      if (detail.selectedVersion.chapters.length > 0) {
        setExpandedChapters({ [detail.selectedVersion.chapters[0].id]: true });
      }
    } catch (error) {
      setErrorMessage(
        error instanceof ApiError ? error.message : 'Error al abrir el detalle del proyecto.',
      );
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadProjects();
  }, [loadProjects]);

  useNonceTrigger(openNewProjectNonce, true, () => setNewProjectOpen(true));
  useNonceTrigger(openStudioProfileNonce, true, () => setStudioModalOpen(true));

  const handleCreateNextVersion = async () => {
    if (!selectedProject) {
      return;
    }
    setErrorMessage(null);
    try {
      const next = await createNextBudgetVersion(
        selectedProject.id,
        selectedProject.selectedVersion.id,
      );
      onNotify(next.versionCode, `Nueva versión ${next.versionCode} clonada en estado BORRADOR.`);
      await Promise.all([loadProjects(), openProjectDetail(selectedProject.id, next.id)]);
    } catch (error) {
      setErrorMessage(error instanceof ApiError ? error.message : 'Error al clonar nueva versión.');
    }
  };

  const versionStatusVariant = (status: string) =>
    status === 'CONGELADO' ? 'solid' : status === 'EMITIDO' ? 'subtle' : 'outline';

  const currentVersion = selectedProject?.selectedVersion ?? null;
  const isDraft = currentVersion?.status === 'BORRADOR';

  return (
    <div className={styles.container}>
      {!selectedProject ? (
        <>
          <ProjectContextBar
            ariaLabel="Resumen de cartera de proyectos"
            left={
              <span className={styles.contextHeading}>
                Cartera de Proyectos de Arquitectura ({projects.length})
              </span>
            }
          />

          {errorMessage ? (
            <div className={styles.errorBox} role="alert">
              {errorMessage}
            </div>
          ) : null}

          {loading && projects.length === 0 ? (
            <div className={styles.emptyState}>Cargando cartera de proyectos...</div>
          ) : projects.length === 0 ? (
            <div className={styles.emptyState}>
              <p className={styles.emptyText}>
                Aún no existen proyectos cargados. Cree un proyecto desde presets constructivos para
                iniciar la versión v1.
              </p>
              {hasTenantScope ? (
                <TechnicalButton variant="primary" size="md" onClick={() => setNewProjectOpen(true)}>
                  Nuevo Proyecto
                </TechnicalButton>
              ) : null}
            </div>
          ) : (
            <div className={styles.projectsGrid}>
              {projects.map((project) => (
                <TechnicalCard
                  key={project.id}
                  code={project.code}
                  title={project.name}
                  headerRight={
                    <StatusBadge
                      label={`${project.activeVersionCode} · ${project.activeVersionStatus}`}
                      variant={versionStatusVariant(project.activeVersionStatus)}
                    />
                  }
                  actions={
                    <TechnicalButton
                      variant="primary"
                      size="sm"
                      onClick={() => void openProjectDetail(project.id, project.activeVersionId)}
                    >
                      Abrir proyecto
                    </TechnicalButton>
                  }
                >
                  <div className={styles.fieldsGrid}>
                    <DataField label="Comitente" value={project.clientName} />
                    <DataField label="Ubicación" value={project.location} />
                    <DataField
                      label="Total Directo"
                      value={formatMoney(project.directTotal, project.baseCurrencyCode)}
                      mono
                    />
                    <DataField label="Versiones" value={`${project.versionCount}`} mono />
                  </div>
                </TechnicalCard>
              ))}
            </div>
          )}
        </>
      ) : (
        <>
          <ProjectContextBar
            ariaLabel="Encabezado del proyecto seleccionado"
            left={
              <span className={styles.contextHeading}>
                {selectedProject.code} · {selectedProject.name}
              </span>
            }
            right={
              <TechnicalButton
                variant="secondary"
                size="sm"
                onClick={() => setSelectedProject(null)}
              >
                Volver al listado
              </TechnicalButton>
            }
          />

          {errorMessage ? (
            <div className={styles.errorBox} role="alert">
              {errorMessage}
            </div>
          ) : null}

          <TechnicalCard
            code={selectedProject.code}
            title="Ficha Comercial y Comitente"
            headerRight={
              <StatusBadge
                label={`${selectedProject.executionTermDays} DÍAS PLAZO`}
                variant="outline"
              />
            }
          >
            <div className={styles.fieldsGrid}>
              <DataField label="Comitente" value={selectedProject.clientName} />
              <DataField label="Ubicación" value={selectedProject.location} />
              <DataField
                label="Sup. Cubierta / Semicub."
                value={`${formatNumber(selectedProject.coveredAreaM2)} / ${formatNumber(selectedProject.semiCoveredAreaM2)} m²`}
                mono
              />
              <DataField
                label="Validez de oferta"
                value={`${selectedProject.offerValidityDays} días`}
                mono
              />
              <DataField
                label="Total Directo Versión"
                value={formatMoney(currentVersion!.directTotal, currentVersion!.baseCurrencyCode)}
                mono
              />
            </div>
          </TechnicalCard>

          <ProjectContextBar
            ariaLabel="Versión y ciclo de vida del presupuesto"
            left={
              <>
                <FormField label="Versión activa" htmlFor="project-version-selector">
                  <TechnicalSelect
                    id="project-version-selector"
                    value={currentVersion!.id}
                    onChange={(e) => void openProjectDetail(selectedProject.id, e.target.value)}
                  >
                    {selectedProject.versions.map((ver) => (
                      <option key={ver.id} value={ver.id}>
                        {ver.versionCode} ({ver.type} · {ver.status})
                      </option>
                    ))}
                  </TechnicalSelect>
                </FormField>
                <div className={styles.statusCluster}>
                  <StatusBadge
                    label={currentVersion!.status}
                    variant={versionStatusVariant(currentVersion!.status)}
                  />
                  {currentVersion!.frozenHashSha256 ? (
                    <span className={styles.hashText}>
                      SHA-256: {currentVersion!.frozenHashSha256.slice(0, 16)}...
                    </span>
                  ) : null}
                </div>
              </>
            }
            right={
              <div className={styles.toolbarActions}>
                {onOpenBudgetApu ? (
                  <TechnicalButton
                    variant="primary"
                    size="sm"
                    onClick={() => onOpenBudgetApu(selectedProject.id, currentVersion!.id)}
                  >
                    Abrir Presupuesto y APU
                  </TechnicalButton>
                ) : null}
                <TechnicalButton
                  variant="secondary"
                  size="sm"
                  disabled={!isDraft}
                  title={
                    isDraft
                      ? 'Comparar y actualizar precios desde Biblioteca Maestra'
                      : 'Solo disponible en versiones BORRADOR'
                  }
                  onClick={() => setSyncModalOpen(true)}
                >
                  Sincronizar Precios Catálogo
                </TechnicalButton>
                <TechnicalButton
                  variant="secondary"
                  size="sm"
                  disabled={currentVersion!.status === 'CONGELADO'}
                  onClick={() => setFreezeModalOpen(true)}
                >
                  Emitir / Congelar
                </TechnicalButton>
                <TechnicalButton
                  variant="secondary"
                  size="sm"
                  onClick={() => void handleCreateNextVersion()}
                >
                  Nueva Versión (vN+1)
                </TechnicalButton>
                <TechnicalButton
                  variant="primary"
                  size="sm"
                  onClick={() => setAdditionalModalOpen(true)}
                >
                  Crear Adicional
                </TechnicalButton>
              </div>
            }
          />

          {currentVersion!.chapters.length === 0 ? (
            <div className={styles.emptyState}>
              Esta versión aún no contiene rubros clonados.
            </div>
          ) : (
            <div className={styles.chapterList}>
              {currentVersion!.chapters.map((chapter) => {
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
                      <span className={styles.mono}>
                        {formatMoney(chapter.directSubtotal, currentVersion!.baseCurrencyCode)}
                      </span>
                    </div>

                    {isOpen ? (
                      <div className={styles.nested}>
                        {chapter.subChapters.map((sub) => (
                          <div key={sub.id} className={styles.subCard}>
                            <div className={styles.subTitle}>
                              <span className={styles.codeLabel}>{sub.code}</span>
                              <strong>{sub.name}</strong>
                            </div>
                            {sub.items.map((item) => (
                              <article key={item.id} className={styles.itemCard}>
                                <div className={styles.itemTop}>
                                  <div className={styles.subTitle}>
                                    <span className={styles.codeLabel}>{item.code}</span>
                                    <strong>{item.name}</strong>
                                    <span className={styles.mono}>
                                      ({formatNumber(item.quantity)} {item.unit})
                                    </span>
                                  </div>
                                  <StatusBadge
                                    label={`SUB ${formatNumber(item.directSubtotal)}`}
                                    variant="solid"
                                  />
                                </div>

                                {item.resources.map((res) => (
                                  <div key={res.id} className={styles.apuLine}>
                                    <span>
                                      <span className={styles.mono}>{res.resourceCode}</span> ·{' '}
                                      {res.resourceName} ({res.unit})
                                    </span>
                                    <span className={styles.mono}>
                                      Cons: {formatNumber(res.yield, 4)} · Desp:{' '}
                                      {formatPercent(res.wastePercentage)} · PU:{' '}
                                      {formatMoney(res.unitPrice, res.currencyCode)} · CD:{' '}
                                      {formatNumber(res.directCost)}
                                    </span>
                                  </div>
                                ))}
                              </article>
                            ))}
                          </div>
                        ))}
                      </div>
                    ) : null}
                  </section>
                );
              })}
            </div>
          )}
        </>
      )}

      {newProjectOpen ? (
        <NewProjectModal
          onClose={() => setNewProjectOpen(false)}
          onCreated={(created, options) => {
            setNewProjectOpen(false);
            setSelectedProject(created);
            onNotify(created.code, `Proyecto ${created.code} creado con versión v1 en BORRADOR.`);
            void loadProjects();
            if (options?.openInBudget && onOpenBudgetApu) {
              onOpenBudgetApu(created.id, created.selectedVersion.id);
            }
          }}
        />
      ) : null}

      {studioModalOpen ? (
        <StudioProfileModal
          onClose={() => setStudioModalOpen(false)}
          onSaved={(msg) => {
            setStudioModalOpen(false);
            onNotify('STUDIO', msg);
          }}
        />
      ) : null}

      {freezeModalOpen && selectedProject && currentVersion ? (
        <FreezeIssueModal
          projectId={selectedProject.id}
          version={currentVersion}
          onClose={() => setFreezeModalOpen(false)}
          onCompleted={(updated, msg) => {
            setFreezeModalOpen(false);
            onNotify(updated.versionCode, msg);
            void Promise.all([
              loadProjects(),
              openProjectDetail(selectedProject.id, updated.id),
            ]);
          }}
        />
      ) : null}

      {additionalModalOpen && selectedProject && currentVersion ? (
        <CreateAdditionalModal
          projectId={selectedProject.id}
          baseVersionId={currentVersion.id}
          baseVersionCode={currentVersion.versionCode}
          onClose={() => setAdditionalModalOpen(false)}
          onCreated={(created) => {
            setAdditionalModalOpen(false);
            onNotify(created.versionCode, `Adicional ${created.versionCode} creado.`);
            void Promise.all([
              loadProjects(),
              openProjectDetail(selectedProject.id, created.id),
            ]);
          }}
        />
      ) : null}

      {syncModalOpen && selectedProject && currentVersion ? (
        <SyncPricesModal
          projectId={selectedProject.id}
          version={currentVersion}
          onClose={() => setSyncModalOpen(false)}
          onApplied={(msg) => {
            setSyncModalOpen(false);
            onNotify('SYNC', msg);
            void Promise.all([
              loadProjects(),
              openProjectDetail(selectedProject.id, currentVersion.id),
            ]);
          }}
        />
      ) : null}
    </div>
  );
}
