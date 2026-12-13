import { Link } from 'react-router-dom';
import { useAuth } from '../auth/useAuth';
import styles from './LandingPage.module.css';

interface PlatformModule {
  code: string;
  title: string;
  description: string;
}

const PLATFORM_MODULES: PlatformModule[] = [
  {
    code: 'MOD-01',
    title: 'Motor APU Determinista',
    description:
      'Análisis de Precios Unitarios en 5 niveles alfanuméricos (Proyecto, Rubro, Subrubro, Ítem e Insumo) con precisión decimal exacta y redondeo unificado.',
  },
  {
    code: 'MOD-02',
    title: 'Biblioteca Maestra y Presets',
    description:
      'Tipologías precargadas (Húmeda, Madera, Metal, Paisajismo e Interiorismo) con clonación inmutable hacia proyectos e intercambio JSON/SQL.',
  },
  {
    code: 'MOD-03',
    title: 'Esquema Bimonetario e IPC/ICC',
    description:
      'Operación exacta en moneda base y secundaria con tipo de cambio fechado e indexación histórica determinista por IPC e ICC.',
  },
  {
    code: 'MOD-04',
    title: 'Control Real y Explosión de Insumos',
    description:
      'Consolidación de cantidades teóricas y horas de mano de obra, cotizaciones de proveedores, valor abonado y medición de desviaciones y desperdicios.',
  },
  {
    code: 'MOD-05',
    title: 'Gantt y Curva de Inversión',
    description:
      'Programación temporal de rubros e ítems con curva S planificada superpuesta contra avance certificado y erogación efectivamente abonada.',
  },
  {
    code: 'MOD-06',
    title: 'Certificados y Exportación Técnica',
    description:
      'Emisión de presupuestos diferenciados Cliente vs. Profesional, certificados de obra en PDF por triplicado y planillas Excel con fórmulas vivas.',
  },
];

export function LandingPage() {
  const { isAuthenticated, isAdmin } = useAuth();
  const primaryDestination = isAuthenticated ? (isAdmin ? '/admin' : '/app') : '/login';
  const primaryLabel = isAuthenticated ? 'Ingresar al sistema' : 'Iniciar sesión';

  return (
    <div className={styles.page}>
      <header className={styles.header}>
        <div className={styles.brandGroup}>
          <span className={styles.brand}>ArchiPlan</span>
          <span className={styles.brandCode}>SAAS · ARQUITECTURA Y OBRA</span>
        </div>
        <Link to={primaryDestination} className={styles.headerAction}>
          {primaryLabel}
        </Link>
      </header>

      <main className={styles.main}>
        <section className={styles.hero}>
          <p className={styles.kicker}>PLATAFORMA TÉCNICA MULTI-ESTUDIO · CÁLCULO 100 % DETERMINISTA</p>
          <h1 className={styles.title}>
            Presupuestos, Control Económico y Certificación de Obras de Arquitectura
          </h1>
          <p className={styles.lead}>
            Infraestructura en la nube diseñada para estudios de arquitectura que requieren
            trazabilidad completa de costos unitarios, aislamiento estricto por estudio,
            actualización por índices oficiales y documentación contractual reproducible.
          </p>
          <div className={styles.ctaBar}>
            <Link to={primaryDestination} className={styles.primaryCta}>
              {primaryLabel}
            </Link>
            <span className={styles.specBadge}>PRECISIÓN: NUMERIC(18,4) / NUMERIC(18,6)</span>
            <span className={styles.specBadge}>AISLAMIENTO: MULTI-TENANT</span>
          </div>
        </section>

        <section aria-label="Módulos de la plataforma">
          <h2 className={styles.sectionTitle}>Arquitectura Funcional de la Plataforma</h2>
          <div className={styles.modulesGrid}>
            {PLATFORM_MODULES.map((mod) => (
              <article key={mod.code} className={styles.moduleCard}>
                <div className={styles.moduleCardHeader}>
                  <h3 className={styles.moduleTitle}>{mod.title}</h3>
                  <span className={styles.moduleCode}>{mod.code}</span>
                </div>
                <p className={styles.moduleBody}>{mod.description}</p>
              </article>
            ))}
          </div>
        </section>
      </main>

      <footer className={styles.footer}>
        <span>ARCHIPLAN · PLATAFORMA SAAS DE PRESUPUESTOS DE ARQUITECTURA</span>
        <span>ACCESO PRIVADO HABILITADO MEDIANTE CREDENCIALES DE ESTUDIO</span>
      </footer>
    </div>
  );
}
