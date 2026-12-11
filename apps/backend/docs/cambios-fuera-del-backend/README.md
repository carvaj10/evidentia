# Cambios que el backend necesita fuera de `apps/backend`

El equipo de backend solo modifica `apps/backend`. Lo que necesita en otras partes del monorepo se
propone aquí, con su explicación y su parche, para que lo aplique quien es dueño de cada archivo.

## Estado

| Propuesta | Estado |
|---|---|
| Raíz del monorepo (`docker-compose.yml`, CI, `Makefile`, `.env.example`, documentación) | Aplicada en el PR #2 |
| Contratos (`packages/contracts`: citas, `scope`, `stale`, `gaps`, texto por página, eventos nuevos, `extraction.schema.json` y `analysis-request.schema.json`) | Aplicada en el PR #3 |
| `services/document-engine`: `POST /extract` | Pendiente (abajo) |
| `services/ai-engine`: `POST /agents/investigator/run` y `POST /workflows/case-analysis` | Pendiente (abajo) |

Los parches aplicados se borraron de esta carpeta. Siguen en la historia de git.

Mientras los motores no tengan sus endpoints, la extracción termina en `failed` con
`Evidences.DocumentEngineUnavailable`, y el análisis, con `Analyses.AiEngineUnavailable`.

## Lo que necesita el document-engine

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

## Lo que necesita el ai-engine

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
