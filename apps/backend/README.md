# Evidentia — Backend

API de Evidentia en **.NET 10**. Orquesta casos de disputa, evidencias, análisis con IA e informes,
y es la única puerta de entrada del frontend:

- REST bajo `/api`;
- tiempo real con SignalR en `/hubs/cases`.

Es un monolito modular (Clean Architecture y DDD) sobre **una sola base PostgreSQL**, con un schema
por módulo y sin multitenancy. Usa **Redis** como caché, como backplane de SignalR y para las
claves de la sesión, y **Wolverine** como bus de mensajes, con colas durables.

Se entra con **Google** (cualquier cuenta) y la sesión es una cookie httpOnly. Todo es privado
salvo lo marcado como público. Cada usuario ve solo sus casos y los que le compartieron; el equipo
Evidentia, además, ve estadísticas. Detalle en [Autenticación](#autenticación).

## Requisitos

- [.NET SDK 10.0.300+](https://dotnet.microsoft.com/download) (`global.json`)
- Docker, para PostgreSQL y Redis en local y para las pruebas de integración

## Arranque rápido

Desde `apps/backend`, después de crear tu `src/API/Evidentia.Api/appsettings.Development.json`
(la plantilla está en "Configuración"):

```bash
docker compose up -d --build                  # API + PostgreSQL + Redis en Docker: http://localhost:8000

# o solo las dependencias en Docker y la API con dotnet (para depurar)
docker compose up -d postgres redis
dotnet run --project src/API/Evidentia.Api
```

| URL | Qué es |
|---|---|
| http://localhost:8000/docs | Referencia de la API (Scalar), salvo en producción |
| http://localhost:8000/openapi/v1.json | Documento OpenAPI |
| http://localhost:8000/health | Estado de PostgreSQL y Redis |
| http://localhost:8000/api/error-catalog | Textos ES/EN de cada código de error |
| `ws://localhost:8000/hubs/cases` | Hub SignalR de eventos de caso |

Al arrancar, la API aplica las migraciones de cada módulo y crea el schema `wolverine`.

### Docker Compose del backend

`apps/backend/docker-compose.yml` (proyecto `evidentia-backend`) levanta la API, PostgreSQL 16 y
Redis 7:

- **Configuración:** la API corre en `Development` con tu `appsettings.Development.json` **montado**
  (solo lectura). No se copia en la imagen (`.dockerignore`), así que tus llaves no quedan dentro
  de ninguna imagen. Si cambias el archivo, basta con `docker compose restart api`. Si el archivo no
  existe, compose falla en vez de crear una carpeta en su lugar.
- **Variables del compose:** solo pasa lo que cambia dentro del contenedor: las cadenas de conexión
  hacia `postgres` y `redis`, y las URLs de los motores en `host.docker.internal`.
- **Puertos:** 8000, 5432 y 6379. Se cambian con `BACKEND_PORT`, `POSTGRES_PORT` y `REDIS_PORT`, en
  un `.env` de `apps/backend` (ignorado por git). PostgreSQL se publica solo en `127.0.0.1`: no
  queda expuesto a la red ni choca con un túnel que escuche el 5432 en otra interfaz (por ejemplo,
  `172.17.0.1`, la del puente de Docker).
- **Archivos:** `../../infrastructure/storage` se monta en `/data/storage`, la misma carpeta que lee
  `document-engine`. La API corre con tu UID/GID para poder escribir ahí. Si tu UID no es 1000,
  exporta `UID` y `GID`.

Los motores y el frontend se levantan con el compose de la raíz. Usa `--no-deps`, porque ahí el
`frontend` depende del `backend` anterior (Python), que choca en el puerto 8000:

```bash
# from the monorepo root
docker compose up -d --no-deps ai-engine document-engine frontend
```

El `docker-compose.yml` de la raíz, la CI y el `Makefile` ya ejecutan este backend (PR #2). Lo que
el backend necesita fuera de `apps/backend` se propone en
[`docs/cambios-fuera-del-backend/`](docs/cambios-fuera-del-backend/README.md).

## Configuración

| Clave (variable de entorno) | Qué es | Development |
|---|---|---|
| `ConnectionStrings:Database` (`ConnectionStrings__Database`) | PostgreSQL | `localhost:5432`, base `evidentia` |
| `ConnectionStrings:Cache` (`ConnectionStrings__Cache`) | Redis | `localhost:6379` |
| `Storage:RootPath` (`Storage__RootPath`) | Carpeta de archivos (evidencias, informes) | `infrastructure/storage` del monorepo |
| `Cors:AllowedOrigins` (`Cors__AllowedOrigins__0`) | Orígenes del frontend | `localhost:3000`, `localhost:5173` |
| `Evidences:DocumentEngine:BaseUrl` | URL de `document-engine` | `http://localhost:8002` |
| `Evidences:DocumentEngine:TimeoutSeconds` | Tiempo máximo de cada intento de extracción (hay hasta 3) | `120` |
| `Evidences:DocumentEngine:ExtractOnUpload` | Extraer el texto apenas se sube una evidencia | `true` |
| `Analyses:AiEngine:BaseUrl` | URL de `ai-engine` | `http://localhost:8001` |
| `Analyses:AiEngine:TimeoutSeconds` | Tiempo máximo de cada intento de análisis (hay hasta 2; menos de 14 minutos) | `600` |
| `Identity:Google:ClientId` (`Identity__Google__ClientId`) | ID de cliente OAuth de Google | vacío: el login con Google responde 500 hasta configurarlo |
| `Identity:TeamEmails` (`Identity__TeamEmails__0`) | Correos del equipo Evidentia, separados por comas | vacío |
| `Identity:DevSignIn:Enabled` (`Identity__DevSignIn__Enabled`) | Login local sin Google (`dev:correo`) | `false`. La API no arranca si está activo en Production |

### Archivos de configuración (`src/API/Evidentia.Api/`)

| Archivo | En el repositorio | Qué tiene |
|---|---|---|
| `appsettings.json` | ✅ | **Todos los campos del host**, con valores no sensibles y los secretos vacíos. Es la referencia de lo que hay que llenar |
| `modules.{module}.json` | ✅ | Los campos de cada módulo (Google, motores…), sin secretos |
| `appsettings.{Entorno}.json` | ❌ (`.gitignore`) | Los valores de tu máquina o de un despliegue, secretos incluidos |

Para trabajar en local, crea `appsettings.Development.json`. Basta con lo que cambia respecto de
`appsettings.json`, porque el resto se hereda:

```json
{
  "ConnectionStrings": {
    "Database": "Host=localhost;Port=5432;Database=evidentia;Username=evidentia;Password=evidentia",
    "Cache": "localhost:6379"
  },
  "Storage": {
    "RootPath": "../../../../../infrastructure/storage"
  },
  "Cors": {
    "AllowedOrigins": [ "http://localhost:3000", "http://localhost:5173" ]
  },
  "Identity": {
    "Google": { "ClientId": "<tu client id>.apps.googleusercontent.com" }
  }
}
```

Un campo nuevo se agrega **siempre** a `appsettings.json` (o al `modules.*.json` de su
módulo), vacío si es un secreto, para que el equipo sepa que existe.

Orden de carga (el último gana): `appsettings.json` → `modules.*.json` →
`appsettings.{Entorno}.json` → `modules.*.{Entorno}.json` → user-secrets (solo Development) →
variables de entorno → argumentos de línea de comandos. Los `modules.*.json` son valores por
defecto: un valor de entorno (por ejemplo, el Client ID de Google en `appsettings.Development.json`)
les gana.

En Staging y Production la imagen solo trae `appsettings.json`. Lo del entorno llega por
variables de entorno o por un `appsettings.{Entorno}.json` que la plataforma monte en `/app`.
**No arrancan** si falta alguna de estas claves, y el error las lista todas:
`ConnectionStrings:Database`, `ConnectionStrings:Cache`, `Cors:AllowedOrigins:0` e
`Identity:Google:ClientId`. Como variables de entorno (`:` se escribe `__`):

```bash
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__Database="Host=...;Database=evidentia;Username=...;Password=..."
ConnectionStrings__Cache="redis:6379,password=..."
Cors__AllowedOrigins__0=https://app.tu-dominio.com
Identity__Google__ClientId=....apps.googleusercontent.com
Identity__TeamEmails__0=ana@evidentia.com,luis@evidentia.com
Evidences__DocumentEngine__BaseUrl=http://document-engine:8002
Analyses__AiEngine__BaseUrl=http://ai-engine:8001
Aws__S3__Folder=production
# Optional: JSON logs, one per line, for a log collector
Serilog__WriteTo__0__Name=Console
Serilog__WriteTo__0__Args__formatter="Serilog.Formatting.Compact.RenderedCompactJsonFormatter, Serilog.Formatting.Compact"
```

La imagen fija `Storage__RootPath=/data/storage`, una carpeta que ya existe y pertenece al
usuario de la app. Monta ahí un volumen para conservar los archivos.

- Los secretos **nunca** van en el repositorio: se pasan por variables de entorno o, en local, por
  `dotnet user-secrets` (`dotnet user-secrets set Identity:Google:ClientId ... --project src/API/Evidentia.Api`).

### AWS (S3, correo con SES y SMS con SNS)

Los servicios viven en `Common` y se inyectan por interfaz:

| Interfaz | Servicio | Qué hace |
|---|---|---|
| `IEmailSender` | SES (API v2) | `SendAsync(new EmailMessage(to, subject, html, text))`, hasta 50 destinatarios |
| `ISmsSender` | SNS | `SendAsync(new SmsMessage("+573001234567", text))` |
| `IFileStorage` | S3 o disco | Con `Storage:Provider=S3` guarda en `Aws:S3:BucketName`, bajo `Aws:S3:Folder` |

El nodo `Aws` de `appsettings.json` lista los campos: la región, el bucket y la carpeta de S3, el
remitente de SES (`FromAddress`, que debe ser una identidad verificada en SES) y la configuración
de SMS de SNS. Sus valores van en tu `appsettings.{Entorno}.json`. `AccessKey` y `SecretKey`
quedan **vacías en `appsettings.json`**. Si quedan vacías en todas partes, el SDK usa su cadena
de credenciales: variables `AWS_ACCESS_KEY_ID`/`AWS_SECRET_ACCESS_KEY`, el perfil de `~/.aws` o
el rol IAM.

```bash
# local (dotnet run): en tu appsettings.Development.json, o con user-secrets
dotnet user-secrets set Aws:AccessKey "<access key id>" --project src/API/Evidentia.Api
dotnet user-secrets set Aws:SecretKey "<secret access key>" --project src/API/Evidentia.Api


# Staging y Production: variables de entorno
Aws__AccessKey=...
Aws__SecretKey=...
```

- **Permisos IAM**: `ses:SendEmail`, `sns:Publish`, y en el bucket `s3:GetObject`, `s3:PutObject`,
  `s3:DeleteObject` y `s3:ListBucket`. Sin `ListBucket`, S3 responde 403 en vez de 404 por un
  archivo que no existe.
- **SES en sandbox** solo envía a direcciones verificadas. Para escribirle a cualquiera hay que
  pedir a AWS la salida del sandbox.
- **S3 no es el storage por defecto**: `document-engine` lee las evidencias del volumen compartido,
  así que `Storage:Provider` sigue en `Local` hasta que ese motor lea de S3.

En AWS (ECS, EC2), es mejor dejar las llaves vacías y darle un rol IAM a la instancia.
- Si Redis no está disponible al arrancar, la API sigue funcionando (con caché en memoria y SignalR
  de una sola instancia), pero `/health` responde `Unhealthy`.

## Estructura

```
apps/backend/
├── src/
│   ├── API/Evidentia.Api/            # host: Program.cs, migraciones, error-catalog, modules.*.json
│   ├── Common/                        # Domain / Application / Infrastructure / Presentation compartidos
│   └── Modules/
│       ├── Identity/                  # usuarios, login con Google, roles (schema identity)
│       ├── Cases/                     # casos, dueño, invitados y estado (schema cases)
│       ├── Evidences/                 # archivos y extracción             (schema evidences)
│       ├── Analyses/                  # orquestación del ai-engine        (schema analyses)
│       └── Reports/                   # informes                          (schema reports)
│           └── Evidentia.Modules.X.{Domain,Application,Infrastructure,Presentation,PublicApi}
├── tests/
│   ├── Evidentia.Common.UnitTests/    # unitarias (sin base)
│   ├── Evidentia.Modules.*.UnitTests/ # unitarias de cada módulo
│   └── Evidentia.IntegrationTests/    # integración (Testcontainers: PostgreSQL + Redis)
├── .claude/                           # reglas y skills para agentes de IA
├── AGENTS.md / CLAUDE.md
├── Directory.Build.props              # net10.0, analizadores, warnings como errores
└── Directory.Packages.props           # versiones centralizadas de NuGet
```

`Identity`, `Cases`, `Evidences` y `Analyses` ya tienen entidades, migraciones y endpoints.
`Reports` tiene solo el esqueleto (proyectos, DbContext, schema y registro).

## Pruebas

```bash
dotnet test Evidentia.slnx                     # todo (Docker debe estar corriendo)
dotnet test tests/Evidentia.Common.UnitTests   # unitarias de Common, sin Docker
dotnet test tests/Evidentia.Modules.Cases.UnitTests
dotnet test tests/Evidentia.Modules.Evidences.UnitTests
dotnet test tests/Evidentia.Modules.Analyses.UnitTests
make test-backend                              # desde la raíz del monorepo
```

Hay **dos tipos**:

- **unitarias con mocks** (NSubstitute, sin base de datos);
- **de integración**: la API completa contra PostgreSQL y Redis reales en Testcontainers, en un
  solo proyecto. Los motores (`document-engine` y `ai-engine`) se simulan con un contenedor
  WireMock: ninguna prueba llama a los reales ni a Claude.

No se usa SQLite ni EF InMemory. Si el pull de imágenes falla con `authentication required`, haz
`docker login`, o ejecuta con `DOCKER_CONFIG` apuntando a un directorio vacío.

## Migraciones

Hay una por módulo, sobre su propio schema:

```bash
dotnet tool restore
dotnet ef migrations add AddCaseParties \
    --project src/Modules/Cases/Evidentia.Modules.Cases.Infrastructure \
    --startup-project src/API/Evidentia.Api \
    --context CasesDbContext \
    --output-dir Database/Migrations
```

## Convenciones de la API

- **JSON en snake_case**, igual que `packages/contracts` (`case_id`, `created_at`, enums como
  `"collecting"`).
- **Errores**: Problem Details con un array `errors[]` siempre presente. Cada elemento trae `code`,
  `type` y `parameters`. El frontend muestra el texto buscando el `code` en `/api/error-catalog` y
  rellenando los `{placeholders}` con `parameters`.

```json
{
  "title": "Cases.NotFound",
  "status": 404,
  "errors": [{ "code": "Cases.NotFound", "type": "not_found", "parameters": { "caseId": "0193f..." } }]
}
```

## Tiempo real (SignalR)

1. El cliente se conecta a `/hubs/cases` e invoca `JoinCase(caseId)` por cada caso que muestra.
2. Recibe en `ReceiveCaseEvent` mensajes con la forma de `event.schema.json`:
   `{ type, case_id, timestamp, payload }`.
3. Los tipos son `evidence.uploaded`, `evidence.processed`, `evidence.failed`, `agent.started`,
   `agent.progress`, `agent.completed` y `report.ready`.

```ts
import { HubConnectionBuilder } from "@microsoft/signalr";

const connection = new HubConnectionBuilder()
  .withUrl("http://localhost:8000/hubs/cases", { withCredentials: true, headers: { "X-Evidentia-Client": "web" } })
  .withAutomaticReconnect()
  .build();
connection.on("ReceiveCaseEvent", (event) => console.log(event.type, event.payload));
connection.onreconnected(() => connection.invoke("JoinCase", caseId)); // groups do not survive a reconnect
await connection.start();
await connection.invoke("JoinCase", caseId);
```

Los eventos **avisan**; el estado se lee por REST. Con varias instancias del backend, Redis reparte
los eventos entre todas. El hub exige sesión, y `JoinCase` rechaza (`HubException`) un caso que el
usuario no puede ver.

## Autenticación

1. El frontend muestra el botón **Sign in with Google** y recibe un `credential` (ID token).
2. Lo envía a `POST /api/auth/google`. La API valida el token con Google, crea o actualiza el
   usuario y responde con la cookie `evidentia_session` (httpOnly, SameSite=Lax, 8 h deslizantes).
3. Desde ahí, el frontend llama con `credentials: "include"` y la cabecera `X-Evidentia-Client`
   en todo POST, PUT, PATCH o DELETE (protección CSRF).

| Endpoint | Quién | Qué hace |
|---|---|---|
| `POST /api/auth/google` | público | Inicia sesión con el `credential` de Google |
| `POST /api/auth/logout` | público | Cierra la sesión |
| `GET /api/auth/me` | con sesión | Usuario actual y su rol (`client` o `team`), o 401 |
| `POST /api/cases` · `GET /api/cases` · `GET /api/cases/{id}` | con sesión | Crear, listar y ver **sus** casos y los compartidos |
| `PUT /api/cases/{id}` | con sesión | Editar el título y la descripción (solo el dueño, 204) |
| `GET /api/cases/{id}/members` · `POST /api/cases/{id}/members` | con sesión | Ver quién tiene acceso; invitar por correo (solo el dueño) |
| `POST /api/cases/{id}/evidences` · `GET /api/cases/{id}/evidences` | con sesión | Subir y listar las evidencias del caso (dueño e invitados) |
| `GET /api/cases/{id}/evidences/{evidence_id}` · `.../content` | con sesión | Ver una evidencia con su texto extraído; descargar el archivo original |
| `POST /api/cases/{id}/evidences/{evidence_id}/extract` | con sesión | Reintentar la extracción de una evidencia `failed` (202) |
| `DELETE /api/cases/{id}/evidences/{evidence_id}` | con sesión | Borrar una evidencia (quien la subió o el dueño del caso, 204) |
| `POST /api/cases/{id}/analyze` | con sesión | Analizar el caso con IA en segundo plano (202 `{ "id": run_id }`) |
| `GET /api/cases/{id}/analyses` | con sesión | La última corrida con su avance y los análisis con sus citas |
| `GET /api/statistics/cases` · `GET /api/statistics/users` | equipo | Estadísticas agregadas |

- Un caso ajeno responde **404**, igual que uno inexistente.
- Sin sesión responde **401** (`Security.Unauthenticated`); sin permiso, **403** (`Security.Forbidden`).
- El rol `team` se calcula en cada petición desde `Identity:TeamEmails`: agregar o quitar un correo
  aplica de inmediato.

La guía para crear el cliente OAuth en Google Cloud y conectar el frontend está en
[`docs/auth-google.md`](docs/auth-google.md). Cómo consumir toda la API desde el frontend (tipos,
cliente HTTP, errores, evidencias, análisis y tiempo real) está en
[`docs/frontend/`](docs/frontend/README.md). En local, sin cliente de Google todavía, puedes
poner `"DevSignIn": { "Enabled": true }` en el nodo `Identity` de tu `appsettings.Development.json`
y enviar `{"credential": "dev:tu@correo.com"}`.

## Evidencias

1. `POST /api/cases/{id}/evidences` recibe un multipart con el campo `file`: PDF, JPG, PNG, WEBP,
   DOCX, o un chat exportado de WhatsApp (TXT o ZIP). Máximo 50 MB por archivo y 100 por caso.
   - El tipo sale de la extensión y se comprueba con los primeros bytes. Un PDF renombrado a
     `.png` responde `Evidences.ContentMismatch`.
   - El mismo archivo dos veces en un caso (mismo SHA-256) responde 409 `Evidences.Duplicate`.
   - El archivo se guarda en `cases/{case_id}/evidences/{evidence_id}{ext}` del storage. El nombre
     original solo se guarda como dato.
2. Responde `{ "id": ... }` y avisa por SignalR con `evidence.uploaded`. La extracción corre en
   segundo plano (`ExtractOnUpload`): la evidencia pasa a `processing` y luego a `processed`
   (`evidence.processed`, con las páginas) o a `failed` (`evidence.failed`, con el código de
   error).
3. Una evidencia `failed` se reintenta con `POST .../extract`.
4. `DELETE .../evidences/{evidence_id}` borra la evidencia, su texto, su archivo y su análisis, y
   avisa con `evidence.deleted`. Después se puede volver a subir el mismo archivo.
   - Pueden borrarla quien la subió y el dueño del caso. Cualquier otro invitado recibe 403
     `Evidences.CannotDelete`.
   - 409 mientras el motor lee su texto (`Evidences.InvalidStatus`) o mientras se analiza el caso
     (`Evidences.AnalysisInProgress`).

Estados: `uploaded` → `processing` → `processed` | `failed`.

La lista y el detalle siguen `evidence.schema.json`: además del tipo, el nombre y el estado, traen
`content_type`, `size_bytes`, `failure_code` (el código del catálogo mientras está `failed`),
`created_at` y `updated_at`. El detalle agrega `extracted_text` y `pages[]` (`number`, `text`), que
es el texto que citan los análisis. Los `facts[]` del contrato no se guardan.

La extracción llama a `POST {Evidences:DocumentEngine:BaseUrl}/extract` con la ruta relativa del
archivo, y el motor lo lee del volumen compartido. El contrato es
`packages/contracts/extraction.schema.json`, y lo que le falta al motor está en
[`docs/cambios-fuera-del-backend/`](docs/cambios-fuera-del-backend/README.md). Mientras el motor no
lo tenga, las evidencias terminan en `failed` con
`Evidences.DocumentEngineUnavailable`. Para que se queden en `uploaded`, pon
`"ExtractOnUpload": false` en tu `appsettings.Development.json`.

- El cliente reintenta dos veces los errores transitorios (5xx, red, timeout). Si el motor
  responde 400, 413, 415 o 422, el archivo no se puede leer: `Evidences.ExtractionFailed`, sin
  reintentos.
- Los logs nunca llevan nombres de archivo ni texto extraído.

## Análisis con IA

El análisis corre solo cuando el usuario lo pide (botón «Analizar»):

1. `POST /api/cases/{id}/analyze` crea una **corrida** y responde 202 con su `id`. Errores:
   - 400 `Analyses.NoProcessedEvidence`: ninguna evidencia del caso tiene texto todavía;
   - 409 `Analyses.AlreadyRunning`: el caso ya tiene una corrida en curso.
2. En segundo plano, un mensaje por paso (así ninguno pasa del límite de 15 minutos de Wolverine):
   - **documentos**: cada evidencia procesada que no tiene análisis va al agente `investigator`
     (`POST /agents/investigator/run`). Una evidencia se analiza una sola vez: una corrida nueva
     solo analiza las que faltan;
   - **caso**: la descripción y todas las evidencias van a `POST /workflows/case-analysis`, que
     responde un análisis por agente. La corrida termina `completed`.
3. Cada afirmación del motor trae citas (`source`, `evidence_id`, `page`, `quote`). El backend
   descarta la cita cuyo `quote` no esté en la página citada o en la descripción, y la afirmación
   que se queda sin citas. Los logs cuentan cuántas descartó, sin texto.
4. `GET /api/cases/{id}/analyses` devuelve `latest_run` (`status`, `step`, `documents_analyzed`,
   `documents_total`, `failure_code`) e `items`: el análisis de cada evidencia y los del caso de la
   última corrida que los completó.

Estados de una corrida: `queued` → `running` → `completed` | `failed`. Avisos por SignalR:
`agent.progress` (paso y avance), `evidence.analyzed`, `analysis.completed` y `analysis.failed`
(con el código de error). Llegan en cualquier orden: el frontend recarga por REST.

- Si el motor rechaza la petición (400, 413 o 422), la corrida falla con `Analyses.Rejected`. Si no
  responde o falla (404, 5xx, red, timeout, respuesta inválida), con `Analyses.AiEngineUnavailable`.
  En los dos casos se puede volver a pedir el análisis.
- El cliente reintenta una vez los errores transitorios: cada intento vuelve a ejecutar los agentes.
- Los análisis del caso quedan `stale: true` hasta el siguiente análisis cuando una evidencia
  nueva termina de procesarse, cuando se borra una o cuando el dueño cambia la descripción. Al
  borrar una evidencia, su análisis desaparece; los del caso conservan las citas a ella, y el
  frontend debe mostrarlas como de una evidencia borrada.
- **Corrida abandonada**: si el trabajo en segundo plano muere (agota sus reintentos), la corrida
  queda `running` sin moverse. Tras 30 minutos sin avanzar, el siguiente «Analizar» la cierra como
  `failed` (`Analyses.Abandoned`) y empieza otra.

Lo que el backend envía al ai-engine es `packages/contracts/analysis-request.schema.json`. Los
endpoints que le faltan al motor están en
[`docs/cambios-fuera-del-backend/`](docs/cambios-fuera-del-backend/README.md). Mientras el motor no
los tenga, las corridas terminan en `failed` con `Analyses.AiEngineUnavailable`.

## Pendiente

- **Invitaciones**: todavía no se puede retirar una invitación ni transferir un caso.
- **`document-engine`**: le falta `POST /extract` (ver `docs/cambios-fuera-del-backend/`).
- **`ai-engine`**: le faltan `POST /agents/{agent}/run` y `POST /workflows/case-analysis` (ver
  `docs/cambios-fuera-del-backend/`).
- **Extracción que se queda en `processing`**: si el trabajo en segundo plano muere después de
  agotar sus reintentos, la evidencia no se puede reintentar ni borrar. Falta la misma salida por
  tiempo que ya tienen las corridas de análisis.
- **Estado del caso**: todo caso se queda en `draft`. Falta decidir qué cambia el estado.
- **Informes**: el módulo `Reports` es solo un esqueleto. Falta decidir quién redacta el informe y
  en qué formato.

## Para agentes de IA

Lee [`AGENTS.md`](AGENTS.md). Las reglas por capa están en `.claude/rules/` y los procedimientos
(`add-feature`, `add-entity`, `add-tests`, `add-integration-tests`, `add-realtime-event`,
`ca-review`…) en `.claude/skills/`.
