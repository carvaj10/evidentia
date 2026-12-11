# 6. Análisis con IA

El análisis corre **solo cuando el usuario lo pide** (botón «Analizar»). Lo puede pedir el dueño o
un invitado. Se hace en segundo plano y por pasos:

1. **Documentos**: cada evidencia `processed` que todavía no tiene análisis pasa por el agente
   `investigator`. Una evidencia se analiza una sola vez: un análisis nuevo solo procesa las que
   faltan.
2. **Caso**: la descripción y todas las evidencias se analizan juntas, y el resultado es un
   análisis por agente (`verifier`, `contractual`, `negotiator`…).

Cada afirmación trae **citas** con el texto exacto en que se apoya. El backend comprueba que ese
texto esté de verdad en la página citada o en la descripción, y descarta lo que no se pueda
comprobar.

## Endpoints

| Método y ruta | Respuesta | Errores |
|---|---|---|
| `POST /api/cases/{caseId}/analyze` | 202 `{ id }` (el id de la corrida) | 400 `Analyses.NoProcessedEvidence`; 409 `Analyses.AlreadyRunning`; 404 `Cases.NotFound` |
| `GET /api/cases/{caseId}/analyses` | 200 `CaseAnalyses` | 404 `Cases.NotFound` |

```ts
// src/services/analyses.ts
import type { CaseAnalyses, IdResponse } from "../types/api";
import { api } from "./api";

export const analyzeCase = (caseId: string) =>
  api<IdResponse>(`/api/cases/${caseId}/analyze`, { method: "POST" });

export const getAnalyses = (caseId: string) => api<CaseAnalyses>(`/api/cases/${caseId}/analyses`);
```

## La corrida: `latest_run`

`GET .../analyses` devuelve la última corrida. Con ella se pinta el botón y el avance, también al
volver a abrir la página en medio de un análisis.

| `latest_run` | Qué mostrar |
|---|---|
| `null` | Nunca se analizó: botón **Analizar** |
| `status: "queued"` | «En cola…», sin botón |
| `status: "running"`, `step: "documents"` | «Analizando documentos: `documents_analyzed` de `documents_total`» |
| `status: "running"`, `step: "case"` | «Analizando el caso…» (un solo paso, puede tardar minutos) |
| `status: "completed"` | Los resultados, y **Analizar de nuevo** si alguno está `stale` |
| `status: "failed"` | El texto de `failure_code` y **Reintentar** |

Los `failure_code` posibles:

| Código | Qué pasó | ¿Reintentar? |
|---|---|---|
| `Analyses.AiEngineUnavailable` | El motor de IA no respondió o respondió algo inválido | Sí, más tarde |
| `Analyses.Rejected` | El motor no pudo analizar el caso | Sí, pero puede volver a fallar |

- **Habilita «Analizar»** solo si hay al menos una evidencia `processed` y no hay una corrida
  activa. Si de todos modos llega 400 o 409, muestra el texto y recarga.
- **Corrida atascada**: si el trabajo en segundo plano muere, la corrida se queda `queued` o
  `running` sin avanzar. Cuenta como activa solo si su `updated_at` tiene **menos de 30 minutos**.
  Si es más vieja, habilita «Analizar»: el backend la cierra como `failed`
  (`Analyses.Abandoned`) y empieza otra.

```ts
import type { AnalysisRun } from "../types/api";

const ABANDONED_AFTER_MS = 30 * 60 * 1000;

export function isRunActive(run: AnalysisRun | null, now = Date.now()) {
  return (
    run !== null &&
    (run.status === "queued" || run.status === "running") &&
    now - Date.parse(run.updated_at) < ABANDONED_AFTER_MS
  );
}
```
- Mientras la corrida esté activa, **no se pueden borrar evidencias** (409
  `Evidences.AnalysisInProgress`): deshabilita **Borrar** en ese tiempo.
- El avance llega por tiempo real (`agent.progress`, `evidence.analyzed`, `analysis.completed` y
  `analysis.failed`, ver [07-tiempo-real](07-tiempo-real.md)). Sin conexión en vivo, recarga
  `GET .../analyses` cada 3 a 5 segundos mientras la corrida esté `queued` o `running`.

## Los resultados: `items`

`items` trae dos clases de análisis:

| `scope` | Cuántos | `evidence_id` | `agent` |
|---|---|---|---|
| `document` | Uno por evidencia analizada | La evidencia | `investigator` |
| `case` | Uno por agente, de la última corrida que llegó al paso del caso | `null` | `verifier`, `contractual`, `negotiator`, `reporter`, `auditor`… |

Cada análisis tiene:

| Campo | Qué es | Dónde mostrarlo |
|---|---|---|
| `summary` | Resumen en un párrafo | Cabecera de la tarjeta del agente |
| `findings[]` | Hallazgos con `severity` (`info`, `low`, `medium`, `high`) | Lista, ordenada por severidad |
| `contradictions[]` | Dos afirmaciones que chocan (`statement_a`, `statement_b`) y su explicación | Lado a lado |
| `timeline[]` | Hechos con fecha (`timestamp`) | `features/timeline`: junta los de todos los análisis y ordénalos por fecha |
| `gaps[]` | Lo que falta para sostener el caso (pruebas, datos) | Lista de «qué falta» |
| `confidence` | De 0 a 1, o `null` | Indicador opcional |
| `stale` | `true`: algo cambió después de este análisis | Aviso «Desactualizado» y **Analizar de nuevo** |

Sugerencias:

- `features/agents`: una tarjeta por análisis de `scope: "case"`, con el nombre del agente.
- `features/evidences`: en el detalle de una evidencia, su análisis de `scope: "document"`.
- `features/negotiation`: el análisis con `agent: "negotiator"`.
- Un agente puede no aparecer: el motor responde solo los que pudo completar.

## `stale`: cuándo un análisis queda desactualizado

Los análisis del caso quedan `stale: true` cuando, después de ellos:

- una evidencia nueva termina de procesarse;
- se borra una evidencia;
- el dueño cambia la descripción del caso.

Siguen siendo visibles: muestra el aviso y el botón **Analizar de nuevo**. La siguiente corrida los
reemplaza.

## Citas

Cada hallazgo, contradicción y hecho de la cronología trae `citations[]`:

```json
{ "source": "evidence", "evidence_id": "0193f6a3-...", "page": 2, "quote": "La garantía cubre el motor por 12 meses" }
```

- `source: "evidence"`: muestra el nombre del archivo (búscalo por `evidence_id` en la lista de
  evidencias) y la página. Al hacer clic, abre el texto de la evidencia (`GET .../evidences/{id}`)
  y resalta `quote` con `findQuote` (abajo).
- `source: "description"`: la cita viene de la descripción del caso. `evidence_id` y `page` son
  `null`. Resáltala en la descripción con el mismo `findQuote`.
- **Evidencia borrada**: si el `evidence_id` ya no está en la lista de evidencias, la evidencia se
  borró después del análisis. Muestra la cita como «evidencia eliminada», sin enlace.
- `evidence_ids[]` de un hallazgo o una contradicción repite las evidencias de sus citas. El
  contrato lo marca obsoleto: usa `citations`.

### Resaltar una cita

`quote` no es una copia byte a byte. El backend la acepta si coincide con el texto después de
normalizar los dos lados: mayúsculas, espacios y saltos de línea repetidos, comillas y guiones
tipográficos, y ligaduras (`ﬁ`). Un `indexOf` directo puede fallar. Esta función busca igual que
el backend y devuelve el rango en el texto original:

```ts
// src/features/evidences/findQuote.ts
const PLAIN: Record<string, string> = {
  "‘": "'", "’": "'", "‚": "'", "‛": "'", "′": "'",
  "“": '"', "”": '"', "„": '"', "‟": '"', "″": '"', "«": '"', "»": '"',
  "‐": "-", "‑": "-", "‒": "-", "–": "-", "—": "-", "−": "-",
};

// Same rules as the backend's QuoteText.Normalize; map[i] is the index in the original text of value[i].
function normalize(text: string) {
  let value = "";
  const map: number[] = [];
  let pendingSpace = false;
  let index = 0;
  for (const original of text) {
    for (const c of original.normalize("NFKC")) {
      if (/\s/.test(c)) {
        pendingSpace = value.length > 0;
        continue;
      }
      if (pendingSpace) {
        value += " ";
        map.push(index);
        pendingSpace = false;
      }
      const plain = (PLAIN[c] ?? c).toLowerCase();
      value += plain;
      for (let unit = 0; unit < plain.length; unit++) map.push(index); // one per UTF-16 unit
    }
    index += original.length;
  }
  return { value, map };
}

// [start, end) of the quote in text, or null if it is not there.
export function findQuote(text: string, quote: string): [number, number] | null {
  const haystack = normalize(text);
  const needle = normalize(quote).value;
  const at = needle ? haystack.value.indexOf(needle) : -1;
  if (at < 0) return null;
  const last = haystack.map[at + needle.length - 1];
  return [haystack.map[at], last + (text.codePointAt(last)! > 0xffff ? 2 : 1)];
}
```

- `extracted_text` junta todas las páginas, separadas por una línea en blanco, sin marcar dónde
  empieza cada una. Busca la cita en el texto completo y muestra la página (`page`) como etiqueta.
  El texto página por página (`pages[]`) ya está en el contrato, pero la API todavía no lo envía.
- Si `findQuote` devuelve `null` (un caso raro de normalización), muestra la cita sin resaltar.

## Ejemplo de flujo

```ts
async function onAnalyzeClick(caseId: string) {
  try {
    await analyzeCase(caseId); // 202: it runs in the background
  } catch (error) {
    showError(await errorMessage(error)); // 400 NoProcessedEvidence, 409 AlreadyRunning
  }
  setAnalyses(await getAnalyses(caseId)); // latest_run is now queued or running
  // From here on, useCaseEvents (07) reloads the analyses on every event of the run.
}
```
