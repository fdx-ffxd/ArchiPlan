# ArchiPlan — Plataforma SaaS de Presupuestos, Control Económico y Certificación de Obras de Arquitectura

Plataforma SaaS multi-tenant de cálculo **100 % determinista** (cero IA en lógica de negocio, cero `float`/`double`, aritmética exacta `decimal` con `MidpointRounding.AwayFromZero` y persistencia PostgreSQL `NUMERIC(18,4)` / `NUMERIC(18,6)`), diseñada con estética técnica arquitectónica (vértices a 90°, escala de grises pura `#FFFFFF`–`#000000`, menú superior tipo Ribbon, tarjetas y modales).

---

## Arquitectura del Repositorio

```text
ArchiPlanner/
├── backend/                          # Clean Architecture (.NET 8 + EF Core + PostgreSQL 16–19)
│   ├── Directory.Build.props         # TreatWarningsAsErrors + reglas anti-código-zombi
│   ├── ArchBudget.sln                # Identificador técnico interno de solución bajo marca ArchiPlan
│   ├── src/
│   │   ├── ArchBudget.Domain/        # Entidades, Value Objects (Money, AlphanumericCode) y Motores deterministas
│   │   ├── ArchBudget.Application/   # Casos de uso, DTOs segregados (Cliente blindado vs Profesional) y Servicios
│   │   ├── ArchBudget.Infrastructure/# EF Core + Npgsql, HasQueryFilter multi-tenant, QuestPDF, ClosedXML, Seeders
│   │   └── ArchBudget.WebApi/        # Minimal APIs, JWT + Refresh Token, Hardening SaaS (CORS, Rate Limit, RFC 7807)
│   └── tests/
│       ├── ArchBudget.UnitTests/     # Pruebas unitarias exactas (xUnit + FluentAssertions)
│       └── ArchBudget.IntegrationTests/ # Pruebas de integración, blindaje PDF/Excel, seguridad y E2E de 9 pasos
├── frontend/                         # React 18 + TypeScript + Vite + UI Kit v2 (90°, escala de grises)
│   ├── e2e-browser/                  # Suite Playwright en navegador Chromium real (`npm run test:browser`)
│   └── src/
│       ├── styles/                   # tokens.css y reset.css (border-radius: 0 !important)
│       ├── components/               # UI Kit v2 (TechnicalButton, TechnicalCard, TechnicalModal, NumericInput, etc.) y TopRibbon
│       ├── modules/                  # Landing, Login, Admin, Projects, Budget/APU, Catalog, Economics, Financials,
│       │                             # Procurement, Execution/Variance, Certificates, Planning (Gantt/Curva S), Export
│       ├── services/                 # Cliente HTTP con renovación silenciosa JWT y descarga autenticada
│       └── e2e/                      # Suite E2E completa de recorrido de plataforma
├── infra/
│   ├── docker-compose.yml            # PostgreSQL 16 + Backend .NET 8 + Frontend Nginx
│   ├── backend.Dockerfile
│   ├── frontend.Dockerfile
│   └── nginx.conf                    # Proxy /api + headers de seguridad HTTP
└── docs/
    ├── PRD.md                        # Especificación funcional y arquitectónica maestra
    └── DEPLOYMENT.md                 # Guía operativa, variables de entorno, backups y despliegue Cloud/VPS
```

---

## Módulos Activos (7 Pestañas del Ribbon)

1. **`INICIO / PROYECTOS`**: Cartera `PRY-YYYY-NNN`, configuración comercial y logotipo del estudio (`StudioProfile`), clonación profunda desde los 5 presets (`HUMEDA`, `MADERA`, `METAL`, `PAISAJISMO`, `INTERIORISMO`) y versionado inmutable (`BORRADOR` → `EMITIDO` / `CONGELADO` con hash SHA-256, `v2`, `ADICIONAL`).
2. **`PRESUPUESTO Y APU`**: Cómputo métrico directo, Análisis de Precios Unitarios (`MAT`, `MO`, `EQ`, `SC`) con desperdicio teórico `%`, agregación ascendente determinista, **Control Real y Desviaciones** (pagos efectivamente abonados vs. presupuesto y desperdicio real vs. teórico) y conmutador **Vista Profesional / Vista Cliente**.
3. **`CATÁLOGO Y PROVEEDORES`**: Biblioteca Maestra jerárquica con 5 catálogos estructurales sin precios (`3.0-catalog-scheduling`: 72 rubros, 103 subrubros, 408 ítems, 212 precedencias acíclicas), selección rápida múltiple con condicionantes de mano de obra, importación/exportación **JSON y SQL seguro** (con dry-run), **Explosión Consolidada de Insumos** (cuadratura exacta al centavo + Pareto ABC) y **Proveedores con Cotizaciones Comparativas**.
4. **`COSTOS E ÍNDICES`**: Operación bimonetaria estricta con **Tipo de Cambio fechado** inmutable por versión, series históricas **IPC / ICC**, asistente de reexpresión con dry-run, ventana dedicada de **Costos Indirectos, Honorarios Profesionales, Aportes Previsionales y Colegiales**, e intercambio JSON/SQL.
5. **`CERTIFICADOS`**: Certificación periódica encadenada (`CERT-001`, `CERT-002`...) sobre versiones congeladas/emitidas, bloqueo estricto `<= 100 %`, redeterminación IPC/ICC, fondo de reparo, deducción de anticipo y vista previa oficial por **triplicado**.
6. **`PLANIFICACIÓN Y CURVAS`**: Motor determinista de planificación por cuadrillas **Oficial / Ayudante** (cuello de botella + sincronización de impacto en APU), dependencias **N:M** (`FS`/`SS`/`FF` + `LagDays`), **Ruta Crítica (CPM)**, **Holgura por Redondeo**, calendario laboral configurable (**Lun–Vie / Lun–Sáb** + feriados), **Histograma diario de MO**, diagrama **Gantt** técnico SVG 90° y **Curva de Inversión S** (Planificada, Ajustada por IPC/ICC, Certificada y Efectivamente Abonada).
7. **`EXPORTACIÓN`**: Generación determinista de los 4 entregables documentales:
   - **PDF Cliente** (comercial blindado: único ítem global de indirectos, cero APUs).
   - **PDF Profesional** (legajo técnico completo con anexos de APU, indirectos, explosión, desviaciones y curva S).
   - **PDF Certificado por Triplicado** (`ORIGINAL`, `DUPLICADO`, `TRIPLICADO` con 3 bloques de firma).
   - **Excel Profesional `.xlsx`** con **6 hojas interconectadas mediante fórmulas reales vivas** (`01_Resumen` a `06_Control_y_Curva`).

---

## Inicio Rápido Local

### Con Docker Compose (recomendado)

```bash
cd infra
docker compose up --build -d
```

- Frontend: `http://localhost:3000`
- Backend API / Healthcheck: `http://localhost:8080/api/health`
- PostgreSQL 16: `localhost:5432`

### Desarrollo local (Backend + Frontend)

```bash
# Backend (.NET 8)
cd backend
dotnet build ArchBudget.sln --no-incremental /p:TreatWarningsAsErrors=true
dotnet test ArchBudget.sln --no-build
dotnet run --project src/ArchBudget.WebApi/ArchBudget.WebApi.csproj

# Frontend (Node 20+)
cd frontend
npm ci
npm run lint
npm run check:zombie
npm test
npm run test:e2e
npm run test:browser
npm run build
npm run dev
```

### Credenciales Semilla de Desarrollo (reemplazar obligatoriamente en Producción)

| Rol | Email | Contraseña por defecto |
| --- | --- | --- |
| `Admin` | `admin@archiplan.local` | `Admin1234!` |
| `Professional` (`EST-001`) | `arquitecto@archiplan.local` | `Arqui1234!` |

---

## Documentación Operativa y Despliegue

Consulte [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) para:
- Tabla completa de variables de entorno obligatorias y de seguridad SaaS.
- Despliegue en **Docker Compose**, **VPS Linux (Nginx + TLS Let's Encrypt)**, **Azure Container Apps**, **Railway** y **Fly.io**.
> **Nota de nomenclatura técnica:** Bajo la marca comercial **ArchiPlan**, el nombre técnico interno de la solución .NET (`ArchBudget.*`) y de la base de datos por defecto (`archbudget`) se conserva por compatibilidad con las migraciones EF Core existentes en PostgreSQL 16–19.
- Procedimiento periódico de actualización masiva de precios unitarios, tipos de cambio e índices **IPC/ICC** vía **JSON** y **SQL parametrizado**.
