# REGLAS PERMANENTES DEL REPOSITORIO — SISTEMA SAAS DE PRESUPUESTOS DE ARQUITECTURA

## 1. Stack Obligatorio y Arquitectura
- **Backend:** C# (.NET 8 LTS, ASP.NET Core Web API) bajo Arquitectura Limpia (Domain, Application, Infrastructure, WebApi).
- **Base de Datos:** PostgreSQL con Entity Framework Core y migraciones explícitas.
- **Frontend:** React + TypeScript + CSS puro modular (sin frameworks de UI que impongan bordes redondeados o estilos ajenos).
- **Entorno:** Aplicación Web SaaS en la nube, dockerizable, lista para despliegue en contenedores.
- **Idioma:** Código fuente, tablas y endpoints en inglés técnico uniforme; interfaz de usuario, documentos PDF/XLS y mensajes de validación en español rioplatense/técnico neutro.

## 2. Invariantes Matemáticos y Determinismo Estricto (CERO IA)
- **Prohibición absoluta de IA:** El backend NO puede usar LLMs, heurísticas, estimaciones probabilísticas ni inferencias automáticas en ningún cálculo ni flujo de negocio. Todo resultado debe ser 100 % determinista y reproducible.
- **Prohibición absoluta de punto flotante:** Está terminantemente prohibido usar `float` o `double` en dominio, cálculos, DTOs financieros, entidades o scripts de base de datos.
- **Tipos exactos:**
  - En C#: únicamente `decimal`.
  - En PostgreSQL: `NUMERIC(18,4)` para montos y cantidades; `NUMERIC(18,6)` para coeficientes, rendimientos, tipos de cambio e índices (IPC/ICC).
- **Política única de redondeo:** Todos los redondeos pasan exclusivamente por una clase centralizada `MoneyRounding` (`MidpointRounding.AwayFromZero`).
- **Fuente de verdad:** El backend ejecuta y valida el 100 % de los cálculos financieros y de obra. El frontend solo formatea y presenta resultados devueltos por la API (o previsualiza con réplica exacta sujeta a recálculo del servidor).

## 3. Estética Técnica e Interfaz Obligatoria
- **Geometría:** Vértices estrictamente a 90° (`border-radius: 0 !important;` en absolutamente todos los elementos: botones, tarjetas, modales, inputs, tablas, barras de progreso, gráficos).
- **Paleta cromática (Escala de grises pura):**
  - Fondo de planilla y área de trabajo: `#FFFFFF`
  - Superficies secundarias / tarjetas / ribbon: `#F4F4F4` y `#EAEAEA`
  - Bordes técnicos (1px solid): `#CCCCCC` y `#888888`
  - Estados activos / encabezados técnicos: `#333333` y `#111111`
  - Texto principal y tipografía técnica: `#000000`
  - Sin colores saturados decorativos. Si se requiere diferenciar series en Gantt o Curva de Inversión, usar exclusivamente escala de grises y patrones de trazo técnico (sólido, discontinuo, punteado, achurado).
- **Tipografía:** Fuente técnica negra de alta legibilidad (`IBM Plex Sans` / `Inter` para etiquetas y `IBM Plex Mono` / `JetBrains Mono` con `font-variant-numeric: tabular-nums` para códigos alfanuméricos, cantidades y montos).
- **Navegación y flujo:** Menú superior en formato **Ribbon** (pestañas de módulo + grupos de comandos con botones de geometría recta) y flujo de trabajo basado en **tarjetas jerárquicas y formularios modales** (no edición tipo hoja de cálculo libre en celdas).

## 4. Política de Cero Código Zombi (Obligatoria en cada tarea)
Bajo ningún concepto se permitirá código muerto, huérfano o en desuso en el repositorio.
En **cada** adición, modificación o eliminación de funcionalidades, el agente DEBE:
1. Eliminar archivos, clases, interfaces, DTOs, endpoints, componentes React, hooks, selectores CSS, variables, migraciones obsoletas y dependencias que hayan dejado de usarse.
2. Prohibido comentar bloques de código "por si acaso" o dejar funciones `TODO`/stub sin uso real.
3. Ejecutar verificaciones automáticas antes de cerrar la fase:
   - Backend: `dotnet build --no-incremental /p:TreatWarningsAsErrors=true` (con analizadores activos: `IDE0005`, `IDE0051`, `IDE0052`, `CS0168`, `CS0219`).
   - Frontend: `npm run lint` (`@typescript-eslint/no-unused-vars: error`) + `npx knip` (detección de archivos, exports y dependencias no utilizadas) + auditoría de CSS no referenciado.
4. Entregar al final de cada etapa un breve **Reporte de Purga** listando archivos/símbolos eliminados o confirmando 0 hallazgos de código zombi.

## 5. Política de Pruebas Obligatorias por Etapa
Ninguna fase se considera terminada sin:
- Pruebas unitarias de dominio y cálculos exactos (xUnit + FluentAssertions en C#).
- Pruebas de integración de endpoints con base de datos real o Testcontainers/WebApplicationFactory.
- Pruebas de componentes y flujos en frontend (Vitest + React Testing Library).
- Ejecución completa en verde (`dotnet test` y `npm test`) reportada explícitamente.
