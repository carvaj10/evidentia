# Cambios que el backend necesita fuera de `apps/backend`

El backend pasó de Python (FastAPI) a .NET 10. Algunos archivos de la raíz del monorepo todavía
describen el backend anterior, y el equipo de backend no los modifica: los mantiene quien es dueño
de cada uno. Aquí están los cambios propuestos, listos para aplicar.

```bash
# from the monorepo root
git apply --check apps/backend/docs/cambios-fuera-del-backend/cambios.patch   # dry run
git apply apps/backend/docs/cambios-fuera-del-backend/cambios.patch
```

El parche se puede aplicar entero o por archivo (`git apply --include=docker-compose.yml ...`).

Los contratos van aparte, en `contratos.patch`, porque cambiarlos exige un PR propio aprobado por
todo el equipo (ver [Contratos](#contratos-packagescontracts) al final).

## Qué pasa mientras no se apliquen

| Archivo | Hoy (versión del repositorio) | Efecto en el backend |
|---|---|---|
| `docker-compose.yml` | El servicio `backend` monta `./apps/backend:/app` y le pasa variables de Python (`DATABASE_URL`…). No hay servicio `redis`, y el `frontend` depende del `backend` | El `backend` de la raíz no arranca. Mientras tanto, el backend tiene su propio `apps/backend/docker-compose.yml`, y los demás servicios se levantan con `--no-deps` |
| `.github/workflows/ci.yml` | `apps/backend` está en la matriz de Python (`pip install -r requirements.txt` y `pytest`) | **La CI del backend falla**: ya no hay `requirements.txt` |
| `Makefile` | `make test` ejecuta `pytest` dentro del contenedor del backend | `make test` falla |
| `.env.example` | No tiene las variables de Google ni de AWS | Nadie sabe que existen |
| `README.md`, `docs/api.md`, `docs/architecture.md` | Describen el backend en Python | Documentación desactualizada |

## Qué cambia cada archivo

### `docker-compose.yml`: dueño de la infraestructura local

**Opción recomendada (no incluida en el parche):** quitar de la raíz los servicios `backend` y
`postgres` e incluir el compose del backend, que ya trae la API, PostgreSQL y Redis:

```yaml
include:
  - apps/backend/docker-compose.yml
```

Con eso, el `frontend` pasa a depender de `api` en vez de `backend`. Hace falta Docker Compose 2.20
o posterior.

**Alternativa (la del parche):** mantener el servicio `backend` en la raíz, con estos cambios:

- Nuevo servicio `redis` (`redis:7-alpine`, puerto 6379, con healthcheck). El backend lo usa como
  caché, como backplane de SignalR y para las claves de la cookie de sesión.
- Servicio `backend`:
  - sin el volumen `./apps/backend:/app`;
  - con las variables de .NET (`ConnectionStrings__Database`, `ConnectionStrings__Cache`,
    `Storage__RootPath`, `Cors__AllowedOrigins__0` y las URLs de los motores);
  - con las de Google: `Identity__Google__ClientId: ${GOOGLE_CLIENT_ID:-}`,
    `Identity__TeamEmails__0` e `Identity__DevSignIn__Enabled`;
  - con `user: "${UID:-1000}:${GID:-1000}"`, para que pueda escribir en `infrastructure/storage`;
  - con `depends_on` hacia `redis`.
- Servicio `frontend`: `VITE_GOOGLE_CLIENT_ID: ${GOOGLE_CLIENT_ID:-}`, el mismo ID que el backend.

**No incluido en el parche y recomendado**: hoy todos los servicios cargan el `.env` completo
(`env_file: .env`). Si ahí se ponen `ANTHROPIC_API_KEY` o las llaves de AWS, llegan a todos los
contenedores. Es mejor pasar cada secreto solo al servicio que lo usa: la llave de Claude al
`ai-engine`, y `AWS_ACCESS_KEY_ID`/`AWS_SECRET_ACCESS_KEY` al `backend`.

### `.github/workflows/ci.yml`: dueño de la CI

Saca `apps/backend` de la matriz de Python y agrega un job `backend`:
`dotnet restore` → `dotnet build -c Release` → `dotnet test`. Las pruebas de integración usan
Testcontainers, así que el runner necesita Docker (los runners `ubuntu-latest` lo tienen).

### `Makefile`

`make test` pasa a llamar a `test-backend` (`cd apps/backend && dotnet test Evidentia.slnx`).

### `.env.example`

- Google: `GOOGLE_CLIENT_ID`, `EVIDENTIA_TEAM_EMAILS` y `EVIDENTIA_DEV_SIGN_IN=false`.
- AWS: `AWS_ACCESS_KEY_ID` y `AWS_SECRET_ACCESS_KEY` (correo con SES, SMS con SNS y S3).

### Documentación de la raíz

`README.md`, `docs/api.md` y `docs/architecture.md`: el stack del backend (.NET 10, Redis,
SignalR), los endpoints de autenticación y casos, y el enlace a
[`auth-google.md`](../auth-google.md).

## Contratos (`packages/contracts`)

**Va en su propio PR, aprobado por todo el equipo.** Los cambios son aditivos: ningún campo
existente cambia de tipo ni deja de existir.

```bash
# from the monorepo root
git apply --check apps/backend/docs/cambios-fuera-del-backend/contratos.patch
git apply apps/backend/docs/cambios-fuera-del-backend/contratos.patch
```

La idea de producto que los motiva: cada hallazgo de la IA, sobre un documento o sobre el caso,
cita **dónde** está su respaldo (documento, página y fragmento exacto), y el backend descarta las
citas cuyo fragmento no aparece en el texto. Para eso hace falta el texto por página y una forma
común de citar.

| Archivo | Cambio | Para qué |
|---|---|---|
| `evidence.schema.json` | `pages[]` (`number`, `text`) | El texto por página, que es lo que se cita |
| | `facts[].page` y `facts[].quote` | Que un dato clave diga en qué página y con qué fragmento aparece |
| | `content_type`, `size_bytes`, `failure_code`, `created_at`, `updated_at` | Lo que el frontend necesita para listar las evidencias y explicar un fallo |
| `analysis.schema.json` | `scope` (`document` o `case`) y `evidence_id` | Hay un análisis por documento y otro del caso |
| | `$defs.citation` y `citations[]` en hallazgos, contradicciones y cronología | Hoy `evidence_ids` dice qué documento respalda algo, pero no dónde. Queda marcado como obsoleto, sin quitarlo |
| | `gaps[]` | Lo que le falta al caso (por ejemplo, un reclamo escrito) |
| | `stale` | El análisis del caso quedó viejo porque cambió la descripción o las evidencias |
| `event.schema.json` | `evidence.deleted`, `evidence.analyzed`, `analysis.completed` y `analysis.failed` | Avisar en vivo que se borró una evidencia, que terminó el análisis de un documento o el del caso, o que falló |
| `extraction.schema.json` (nuevo) | Petición y respuesta de `POST /extract` del document-engine | El backend ya llama a ese endpoint (ver abajo) |
| `analysis-request.schema.json` (nuevo) | Lo que el backend envía al ai-engine | Fija el `{ case, evidences[] }` que ya planea el README del ai-engine (ver abajo) |

### Lo que necesita el document-engine

El backend ya tiene implementado el cliente de `POST {document-engine}/extract`, con la forma de
`extraction.schema.json`:

- **Petición:** `evidence_id`, `case_id`, `storage_path` (relativa al volumen compartido, que el
  motor ve en `STORAGE_PATH`), `type` y `content_type`. El archivo no viaja por HTTP.
- **Respuesta 200:** `pages[]` es obligatorio; `metadata` y `facts` son opcionales. Los números
  de página empiezan en 1 y no se repiten.
- **Errores:**
  - `400`, `413`, `415` o `422`: el archivo no se puede leer. La evidencia queda `failed` con
    `Evidences.ExtractionFailed` y no se reintenta.
  - Cualquier otro error, o si el motor no responde: el backend reintenta dos veces. Si sigue
    fallando, la evidencia queda `failed` con `Evidences.DocumentEngineUnavailable` y el usuario
    puede pedir otra extracción.
- **Tiempo:** el backend espera hasta `Evidences:DocumentEngine:TimeoutSeconds` (120 s) por intento.

Mientras el motor no tenga `/extract`, las evidencias quedan en `failed` con
`Evidences.DocumentEngineUnavailable`. Cuando lo tenga, se reintentan con
`POST /api/cases/{case_id}/evidences/{evidence_id}/extract`.

### Lo que necesita el ai-engine

Sigue lo que ya planea su README (`POST /agents/{agent}/run` y `POST /workflows/case-analysis`,
con `{ case, evidences[] }`), con la forma de `analysis-request.schema.json`:

- **Análisis de un documento:** `POST /agents/investigator/run` con `scope: "document"` y una sola
  evidencia, que trae su texto por página (`pages[]`). Responde un `Analysis`.
- **Análisis del caso:** `POST /workflows/case-analysis` con `scope: "case"`, el caso (con su
  `description`) y todas las evidencias procesadas. Responde `Analysis[]`, uno por agente.
- **Citas:** cada hallazgo, contradicción y evento de la cronología lleva `citations[]`, con el
  fragmento copiado tal cual de la página (`source: "evidence"`, `evidence_id`, `page`) o de la
  descripción (`source: "description"`).
  - El backend descarta la cita cuyo fragmento no esté en ese texto. La comparación ignora
    mayúsculas, espacios, saltos de línea, y comillas y guiones tipográficos.
  - Un hallazgo o evento que se quede sin citas válidas se descarta, y una contradicción
    necesita dos.
  - Los fragmentos de menos de 4 caracteres no cuentan.
- **Ids:** el backend asigna `id`, `case_id`, `scope` y `evidence_id`; los que devuelva el motor
  se ignoran.
- **Errores:** `400`, `413` o `422` no se reintentan (`Analyses.Rejected`). Un `5xx`, un timeout o
  un error de red se reintenta **una vez** (cada intento vuelve a ejecutar los agentes). Si sigue
  fallando, `Analyses.AiEngineUnavailable`. Un `404` tampoco se reintenta: es un motor sin ese
  endpoint.
- **Tiempo:** el backend espera hasta `Analyses:AiEngine:TimeoutSeconds` (600 s) por intento, y
  nunca más de 14 minutos por llamada con su reintento.
- **Respuestas imperfectas:** un elemento mal formado (sin título, severidad desconocida, fecha
  ilegible, cita sin `evidence_id` o `page`) se descarta, no el análisis entero. En
  `case-analysis`, un elemento sin `agent` conocido también.
- **Clave de Claude:** solo la usa el ai-engine (`ANTHROPIC_API_KEY` en el `.env` de la raíz); el
  backend nunca la ve.

### Mientras el PR no se apruebe

- **Evidencias**: el backend responde **solo con los campos que el contrato ya tiene**: `id`,
  `case_id`, `type`, `file_name`, `sha256`, `status`, `extracted_text` y `metadata.pages`. Ya
  guarda el texto por página, el tamaño, el tipo MIME, las fechas y el código de fallo, así que
  exponerlos cuando se apruebe el contrato es un cambio pequeño. El código de fallo ya llega en el
  evento `evidence.failed` (`payload.error_code`), cuyo payload es libre.
- **Análisis**: `GET /api/cases/{id}/analyses` **ya devuelve los campos propuestos** (`scope`,
  `evidence_id`, `citations`, `gaps`, `stale`), porque sin las citas el análisis no sirve. También
  llena `evidence_ids`, el campo actual, a partir de las citas. Si el equipo cambia la propuesta,
  el backend se ajusta.
- **Eventos**: el backend ya emite `evidence.deleted`, `evidence.analyzed`, `analysis.completed` y
  `analysis.failed`.
  Un cliente que valide `type` contra el enum actual de `event.schema.json` los rechazaría hasta
  que se apruebe el PR.

### Payload de los eventos nuevos

`event.schema.json` deja el `payload` libre. Lo que envía el backend, en snake_case (la tabla de
todos los eventos está en `apps/backend/.claude/rules/realtime.md`):

| Tipo | Payload |
|---|---|
| `agent.progress` | `run_id`, `step` (`documents` o `case`), `done` y `total` (documentos analizados del caso) |
| `evidence.deleted` | `evidence_id` |
| `evidence.analyzed` | `analysis_id`, `evidence_id` |
| `analysis.completed` | `run_id` |
| `analysis.failed` | `run_id`, `error_code` (por ejemplo `Analyses.AiEngineUnavailable`) |
