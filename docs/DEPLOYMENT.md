# Guía Operativa y de Despliegue en la Nube — ArchiPlan SaaS

Esta guía detalla las variables de entorno, opciones de despliegue productivo, hardening SaaS, backups de PostgreSQL 16–19 y el procedimiento periódico de actualización de precios e índices (JSON / SQL). Bajo la marca **ArchiPlan**, `archbudget` / `ArchBudget.*` se mantiene como identificador técnico interno de base de datos y ensamblados.

---

## 1. Variables de Entorno Requeridas

Configure estas variables mediante secretos de su plataforma cloud o un archivo `.env` protegido (`chmod 600`) junto a `infra/docker-compose.yml`.

### Base de Datos y Runtime
| Variable | Obligatoria | Descripción / Ejemplo |
| --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | Sí | `Production` |
| `ASPNETCORE_URLS` | Sí | `http://+:8080` |
| `ConnectionStrings__DefaultConnection` | Sí | `Host=postgres;Port=5432;Database=archbudget;Username=archbudget;Password=<SECRETO>;SSL Mode=Require` |
| `Storage__StudioLogosPath` | Opcional | Ruta de volumen persistente para logotipos de estudios (por defecto `./storage/studio-logos`; en Docker `/app/storage/studio-logos`). |

### Autenticación JWT (Obligatorio rotar en Producción)
| Variable | Obligatoria | Descripción |
| --- | --- | --- |
| `Jwt__Issuer` | Sí | Emisor del token (ej. `https://api.tudominio.com`) |
| `Jwt__Audience` | Sí | Audiencia permitida (ej. `https://app.tudominio.com`) |
| `Jwt__SigningKey` | Sí | Clave criptográfica aleatoria de **mínimo 32–64 bytes** (`openssl rand -base64 48`). Nunca reutilizar la clave de desarrollo (el arranque en `Production` falla si se detecta la clave dev). |
| `Jwt__AccessTokenMinutes` | No | Minutos de vida del Access Token (recomendado: `15`). |
| `Jwt__RefreshTokenDays` | No | Días de vigencia del Refresh Token con rotación (recomendado: `7`). |

### Seguridad SaaS (CORS y Rate Limiting)
| Variable | Obligatoria | Descripción |
| --- | --- | --- |
| `Cors__AllowedOriginsCsv` | Sí (Prod) | Lista separada por comas de orígenes permitidos (ej. `https://app.tudominio.com`). En producción **no se habilita wildcard**. |
| `RateLimiting__LoginPermitLimit` | No | Intentos máximos por IP en `/api/auth/login` por ventana (defecto: `10`). Superado el límite devuelve HTTP `429` (`application/problem+json`). |
| `RateLimiting__LoginWindowSeconds` | No | Duración de la ventana fija de login en segundos (defecto: `60`). |
| `RateLimiting__SessionPermitLimit` | No | Solicitudes máximas por IP en `/api/auth/refresh` y `/api/auth/logout` por ventana (defecto: `30`). |
| `RateLimiting__SessionWindowSeconds` | No | Duración de la ventana fija de sesión en segundos (defecto: `60`). |
| `ForwardedHeaders__KnownProxies` | No (Prod) | Lista de IPs de reverse proxies confiables para resolver `X-Forwarded-For` / `X-Forwarded-Proto` de forma segura (complementado con `ForwardedHeaders__KnownNetworks` en CIDR). |

### Seeding Inicial (Primer Admin y Estudio Base)
| Variable | Obligatoria | Descripción |
| --- | --- | --- |
| `Seed__Enabled` | Sí | `true` en el primer arranque para crear Admin + 5 presets constructivos. Puede mantenerse `true` (el seeder es idempotente) o pasarse a `false` tras el alta inicial. |
| `Seed__AdminEmail` | Sí | Email del administrador de plataforma. |
| `Seed__AdminPassword` | Sí | Contraseña robusta inicial (mín. 12 caracteres, mayúsculas, minúsculas, números y símbolo). |
| `Seed__AdminFullName` | No | Nombre visible del administrador. |
| `Seed__DefaultTenantCode` | No | Código del primer estudio (ej. `EST-001`). |
| `Seed__DefaultTenantName` | No | Razón social del primer estudio. |
| `Seed__ProfessionalEmail` | Sí | Email del primer usuario profesional del estudio base. |
| `Seed__ProfessionalPassword` | Sí | Contraseña robusta del profesional inicial. |

---

## 2. Hardening SaaS Incluido por Defecto

- **Cabeceras HTTP de seguridad** (tanto en Kestrel/WebApi como en Nginx):
  - `X-Content-Type-Options: nosniff`
  - `X-Frame-Options: DENY`
  - `Referrer-Policy: strict-origin-when-cross-origin`
  - `Permissions-Policy: camera=(), microphone=(), geolocation=()`
  - `X-Permitted-Cross-Domain-Policies: none`
- **Validación fatal de secretos en `Production`:** al iniciar en entornos productivos, `ArchBudget.WebApi` bloquea el arranque si `Jwt:SigningKey` coincide con la clave de desarrollo o si `Seed:Enabled=true` conserva las contraseñas por defecto (`Admin1234!`, `Arqui1234!`).
- **Aislamiento Multi-Tenant determinista**: filtro global `HasQueryFilter` en `ArchBudgetDbContext` sobre todas las entidades `ITenantScopedEntity` e `IGlobalOrTenantEntity`, y siembra económica inicial vía `EconomicDataSeeder` (tipos de cambio e índices base).
- **Manejo global de errores RFC 7807**: excepciones no controladas devuelven `application/problem+json` sin exponer stack traces en `Production`.
- **Límites estrictos de tamaño de archivos y payload**:
  - Logotipos de estudio (`/api/studio/profile/logo`): máximo **2 MB** + verificación de firma binaria y sanitización completa de SVG en `StudioProfileService` (bloqueando `<script>`, manejadores `on*`, `javascript:`, `<foreignObject>` y entidades externas).
  - Importaciones JSON/SQL (`/api/catalog/import/*`, `/api/economics/import/*`): máximo **5 MB**.
  - Límite global Kestrel y Nginx: **10 MB** (HTTP `413 Payload Too Large` en formato RFC 7807).

---

## 3. Opciones de Despliegue

### Opción A: VPS Linux (Ubuntu 24.04) con Docker Compose + Nginx + TLS (Let's Encrypt)

1. Crear archivo `infra/.env` con las variables productivas (`POSTGRES_PASSWORD`, `JWT_SIGNING_KEY`, `CORS_ALLOWED_ORIGINS=https://app.tudominio.com`, credenciales `SEED_*`).
2. Construir y levantar los contenedores:
   ```bash
   cd infra
   docker compose --env-file .env up --build -d
   docker compose ps
   ```
3. Configurar Nginx del host como reverse proxy TLS terminando HTTPS en el puerto 443 con Certbot:
   ```bash
   sudo apt install -y nginx certbot python3-certbot-nginx
   sudo certbot --nginx -d app.tudominio.com
   ```
   En el bloque `server` del host Nginx:
   ```nginx
   server {
       listen 443 ssl http2;
       server_name app.tudominio.com;
       client_max_body_size 10m;

       add_header Strict-Transport-Security "max-age=31536000; includeSubDomains" always;

       location / {
           proxy_pass http://127.0.0.1:3000;
           proxy_set_header Host $host;
           proxy_set_header X-Real-IP $remote_addr;
           proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
           proxy_set_header X-Forwarded-Proto https;
       }
   }
   ```
4. Verificar salud real contra PostgreSQL:
   ```bash
   curl -fsS https://app.tudominio.com/api/health
   ```

### Opción B: Azure Container Apps / Railway / Fly.io

1. **Base de datos gestionada**: Provisionar **PostgreSQL 16** (Azure Database for PostgreSQL Flexible Server, Railway PostgreSQL o Fly Postgres) con SSL habilitado y backups automáticos diarios.
2. **Contenedor Backend (`infra/backend.Dockerfile`)**:
   - Puerto expuesto: `8080`.
   - Health probe HTTP: `GET /api/health`.
   - Montar volumen persistente en `/app/storage/studio-logos` (o definir `Storage__StudioLogosPath`).
   - Configurar variables de la Sección 1 como secretos.
   - Al iniciar, `ArchBudget.WebApi` ejecuta automáticamente `Database.MigrateAsync()` y el `DatabaseSeeder` idempotente.
3. **Contenedor Frontend (`infra/frontend.Dockerfile`)**:
   - Puerto expuesto: `80`.
   - Apuntar el proxy `/api/` en `infra/nginx.conf` (o las reglas de ingress de la plataforma) al servicio interno del backend.

---

## 4. Estrategia de Backups y Restauración de PostgreSQL 16

### Backup diario automatizado (`pg_dump` formato custom comprimido)

```bash
#!/usr/bin/env bash
set -euo pipefail

BACKUP_DIR="/var/backups/archbudget"
TIMESTAMP="$(date -u +%Y%m%dT%H%M%SZ)"
mkdir -p "$BACKUP_DIR"

docker exec archiplan-postgres \
  pg_dump -U "${POSTGRES_USER:-archbudget}" -d "${POSTGRES_DB:-archbudget}" -Fc \
  > "${BACKUP_DIR}/archiplan_${TIMESTAMP}.dump"

# Retención: conservar últimos 30 días
find "$BACKUP_DIR" -name "archiplan_*.dump" -mtime +30 -delete
```

Programar en `cron` (ej. todos los días a las 03:00 UTC) y replicar los `.dump` cifrados hacia almacenamiento externo (S3 / Azure Blob / Backblaze B2).

### Prueba periódica de restauración

```bash
docker exec -i archiplan-postgres \
  pg_restore -U archbudget -d archiplan_restore_test --clean --if-exists \
  < /var/backups/archbudget/archiplan_YYYYMMDDTHHMMSSZ.dump
```

---

## 5. Guía de Carga Periódica de Precios e Índices (JSON y SQL)

ArchiPlan soporta actualización periódica determinista y auditable con vista previa (**dry-run**) antes de confirmar cambios:

### A. Actualización de Insumos y Precios del Catálogo
1. **Exportar estado actual**:
   - Desde la UI: `CATÁLOGO Y PROVEEDORES` → `JSON / SQL` → Exportar JSON o Script SQL.
   - Por API: `GET /api/catalog/export/json?scope=tenant` o `GET /api/catalog/export/sql?scope=tenant`.
2. **Preparar actualización JSON (`schemaVersion: "1.0"`)**:
   ```json
   {
     "schemaVersion": "1.0",
     "scope": "tenant",
     "dryRun": true,
     "resources": [
       {
         "code": "MAT-0001",
         "type": "Material",
         "name": "Cemento Portland Normal (bolsa 50kg)",
         "unit": "bolsa",
         "currencyCode": "ARS",
         "unitPrice": 12450.0000,
         "effectiveDate": "2027-02-01"
       }
     ]
   }
   ```
3. **Validar en Dry-Run y Aplicar**:
   - Enviar primero con `"dryRun": true` a `POST /api/catalog/import/json` para auditar altas/modificaciones exactas.
   - Confirmar enviando `"dryRun": false`.
4. **Actualización por Lote SQL Seguro**:
   - `POST /api/catalog/import/sql-batch` acepta únicamente sentencias parametrizadas permitidas (`INSERT INTO catalog_resources ... ON CONFLICT DO UPDATE`), ejecutadas dentro de una transacción con rollback total ante cualquier sentencia no permitida o error de sintaxis.
5. **Propagación controlada a proyectos**:
   - Los presupuestos `EMITIDO` y `CONGELADO` son **inmutables** y nunca se alteran al actualizar el catálogo.
   - En presupuestos en estado `BORRADOR`, el arquitecto puede ejecutar explícitamente **"Sincronizar precios desde Biblioteca Maestra"** con vista previa de diferencias.

### B. Actualización de Tipos de Cambio e Índices IPC / ICC
1. Exportar/respaldar series vigentes vía `GET /api/economics/export/json` o `GET /api/economics/export/sql`.
2. Importar nuevos períodos mensuales (`YYYY-MM`) de `IPC` / `ICC` o cotizaciones fechadas de moneda vía `COSTOS E ÍNDICES` → `JSON / SQL` (`POST /api/economics/import/json` o `POST /api/economics/import/sql-batch`) con dry-run previo.
3. Reexpresar presupuestos en `BORRADOR` mediante el asistente **"Reexpresar obra"** (aplicable a todos los insumos locales, solo Materiales o solo Mano de Obra, con registro en `AuditLog`).
