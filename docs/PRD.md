# PRD — Plataforma SaaS de Presupuestos, Control y Certificación de Obras de Arquitectura

## 1. Propósito del Sistema
Aplicación web SaaS en la nube para arquitectos y estudios de arquitectura que permite presupuestar obras con Análisis de Precios Unitarios (APU) exactos, gestionar bibliotecas maestras y plantillas por tipología constructiva, operar en esquema bimonetario con indexación IPC/ICC, emitir presupuestos diferenciados (Cliente vs. Profesional), controlar costos efectivamente abonados (desviaciones y desperdicios), gestionar cronogramas Gantt, analizar curvas de inversión y emitir certificados de obra por triplicado.

## 2. Roles y Acceso (SaaS desde el inicio)
- **Landing Page pública:** Presentación técnica de la plataforma y acceso a inicio de sesión / solicitud de cuenta.
- **Usuario Profesional (Tenant/Estudio):** Acceso a sus proyectos, catálogo privado, proveedores, certificados, reportes y configuración comercial del estudio. Inicialmente de uso privado, pero con aislamiento lógico por `TenantId` en toda entidad de negocio.
- **Administrador (Admin Panel):** Gestión de usuarios/tenants, mantenimiento de la Biblioteca Maestra Global de presets, carga y publicación de tablas de índices oficiales (IPC/ICC), carga de bases de precios por JSON/SQL y monitoreo de auditoría.

## 3. Jerarquía y Codificación Alfanumérica Estricta
Estructura obligatoria de 5 niveles:
1. **Proyecto:** `PRY-YYYY-NNN` (ej. `PRY-2026-001`)
2. **Rubro:** `R01`, `R02`, ... `R99`
3. **Subrubro:** `R01.01`, `R01.02`
4. **Ítem:** `R01.01.001` (unidad de medida, cantidad de cómputo, APU completo)
5. **Insumos (dentro del APU):**
   - Materiales: `MAT-0001`
   - Mano de Obra: `MO-0001`
   - Equipos/Herramientas: `EQ-0001`
   - Subcontratos: `SC-0001`

## 4. Biblioteca Maestra, Presets y Clonación Inmutable
- 5 catálogos estructurales globales sin precios precargados (esquema `3.0-catalog-scheduling`, totalizando **72 rubros, 103 subrubros, 408 ítems y 212 precedencias constructivas acíclicas** con condicionantes y productividades de mano de obra):
  1. `HUMEDA` (Obra Húmeda / Tradicional: 21 rubros, 40 subrubros, 170 ítems)
  2. `METAL` (Estructura Metálica / Steel Framing: 14 rubros, 20 subrubros, 69 ítems)
  3. `MADERA` (Construcción en Madera: 14 rubros, 14 subrubros, 60 ítems)
  4. `PAISAJISMO` (Paisajismo y Exteriores: 11 rubros, 15 subrubros, 53 ítems)
  5. `INTERIORISMO` (Arquitectura Interior y Equipamiento: 12 rubros, 14 subrubros, 56 ítems)
- Al crear un proyecto a partir de uno o varios presets (o importar vía selección rápida múltiple), el sistema **clona** rubros, subrubros e ítems al espacio del proyecto sin inventar precios. Las ediciones locales nunca alteran la matriz original.
- Actualización controlada: cambios en precios de la Biblioteca Maestra pueden propagarse explícitamente a presupuestos en estado `BORRADOR`, pero **nunca** modifican presupuestos en estado `EMITIDO` o `CONGELADO` (versiones cerradas).
- Interoperabilidad abierta: importación y exportación estructurada de catálogos, insumos y precios unitarios mediante **JSON** y scripts **SQL** validados con esquema determinista.

## 5. Motor de Cálculo APU, Costos Indirectos y Honorarios
- **APU por Ítem:**
  - Cada insumo del APU tiene: código, tipo, unidad, rendimiento/consumo unitario, porcentaje de desperdicio teórico (`%`), moneda de origen, precio unitario base.
  - $\text{Costo Directo Insumo} = \text{Consumo} \times \left(1 + \frac{\text{Desperdicio \%}}{100}\right) \times \text{Precio Unitario Convertido}$
  - $\text{Costo Directo Ítem} = \sum \text{Costos Directos de Insumos}$
  - $\text{Subtotal Directo Ítem} = \text{Cantidad Cómputo} \times \text{Costo Directo Ítem}$
- **Costos Indirectos (Ventana Modal Dedicada):**
  - Desglose interno (gastos generales de obra, gastos de estructura/estudio, beneficio empresarial, imprevistos, financieros, impuestos configurables).
  - **Regla de Visibilidad Cliente:** El detalle de costos indirectos NUNCA se envía ni renderiza en la vista ni en el PDF del cliente; en su lugar, aparece consolidado como un **único ítem global** (ej. "Costos Indirectos y Gestión de Obra").
- **Honorarios y Aportes Previsionales / Colegiales:**
  - Configurables por proyecto en dos modos: **Porcentaje sobre base seleccionable** o **Monto Global Fijo**.

## 6. Esquema Bimonetario e Indexación (IPC / ICC)
- Moneda base del proyecto (ej. `ARS`) y moneda secundaria (ej. `USD`), cada una con precisión exacta.
- Registro obligatorio de **Tipo de Cambio con Fecha Explícita** (`Fecha`, `MonedaOrigen`, `MonedaDestino`, `ValorExacto`, `Fuente`). Todo snapshot o certificado guarda el tipo de cambio exacto vigente a su fecha.
- Registro histórico de índices **IPC** (Índice de Precios al Consumidor) e **ICC** (Índice del Costo de la Construcción) por período (`YYYY-MM`), editable manualmente y actualizable vía JSON/SQL.
- Motor de reexpresión determinista:
  $$\text{Factor de Ajuste} = \frac{\text{Índice}_{\text{destino}}}{\text{Índice}_{\text{base}}}$$
  Aplicable a simulaciones de actualización de precios y a la Curva de Inversión (nominal vs. indexada).

## 7. Control Real: Desviaciones, Desperdicios y Explosión de Insumos
- **Explosión de Insumos:** Consolidación automática por código de insumo de todas las cantidades teóricas (con desperdicio incluido) y horas de mano de obra de la obra completa.
- **Proveedores:** Registro de proveedores y carga de múltiples cotizaciones por insumo para comparación y selección.
- **Valor Efectivamente Abonado:** Carga por ítem y/o insumo del monto real pagado y la cantidad real adquirida/consumida.
- **Indicadores Deterministas:**
  - $\text{Desviación Económica} = \text{Costo Real Abonado} - \text{Costo Presupuestado}$ (absoluta y `%`).
  - $\text{Desperdicio Real} = \text{Cantidad Real Consumida} - \text{Cantidad Teórica Neta}$ vs. desperdicio previsto en APU.

## 8. Versionado, Certificados, Gantt y Curva de Inversión
- **Versionado:** `v1`, `v2`, ..., más creación de **Adicionales de Obra** vinculados al contrato base sin corromper la línea base.
- **Certificados de Obra:** Selección de ítems del presupuesto vigente, carga de cantidad ejecutada en el período (con validación de no exceder 100 % salvo adicional aprobado, o alerta configurable), cálculo de avance anterior, del período y acumulado, importe a certificar (con opción de redeterminación IPC/ICC) y emisión en **PDF por triplicado** (`ORIGINAL`, `DUPLICADO`, `TRIPLICADO`).
- **Módulo Gantt y CPM:** Motor determinista por cuadrillas **Oficial / Ayudante** (cuello de botella y sincronización de impacto en costos de MO del APU), dependencias **N:M** (`FS`/`SS`/`FF` + `LagDays` con detección de ciclos), **Ruta Crítica (CPM)**, **Holgura por Redondeo**, calendario laboral configurable (**Lun–Vie / Lun–Sáb** + feriados) e **Histograma diario de mano de obra**.
- **Curva de Inversión:** Distribución temporal del costo presupuestado según los días hábiles efectivos del Gantt (curva planificada S y barras mensuales), superpuesta con la curva ejecutada/certificada y la curva efectivamente abonada, con conmutador de moneda y ajuste por IPC/ICC.
- **Interfaz y Verificación:** UI Kit v2 (90° puros, escala de grises), backend .NET 8 sobre **PostgreSQL 16–19** y suite de pruebas E2E en navegador real con **Playwright** (`npm run test:browser`).

## 9. Entregables de Exportación
1. **PDF Cliente:** Membrete, logo del estudio, datos del comitente, plazo, validez, condiciones de pago y exclusiones; rubros/ítems con precios finales, costos indirectos como ítem global único, honorarios/aportes y totales. Sin APUs internos.
2. **PDF Profesional:** Informe técnico completo con APUs desglosados, costos indirectos detallados, explosión de insumos y cuadro de desviaciones/desperdicios.
3. **PDF Certificado por Triplicado:** Documento único con 3 juegos completos rotulados `ORIGINAL`, `DUPLICADO` y `TRIPLICADO`, con numeración correlativa y bloques de firma.
4. **Excel (`.xlsx`):** Diseño técnico limpio en escala de grises y **fórmulas vivas de Excel** (`SUM`, productos, enlaces entre hojas APU → Presupuesto → Resumen) generadas con ClosedXML.
