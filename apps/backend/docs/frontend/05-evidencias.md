# 5. Evidencias

Una **evidencia** es un archivo del caso: un PDF, una foto, un Word o un chat exportado de
WhatsApp. Al subirla, el backend extrae su texto en segundo plano. Solo las evidencias
`processed` entran al análisis con IA.

## Endpoints

| Método y ruta | Cuerpo | Respuesta |
|---|---|---|
| `POST /api/cases/{caseId}/evidences` | multipart, campo `file` | 200 `{ id }` |
| `GET /api/cases/{caseId}/evidences` | — | 200 `EvidenceSummary[]`, de la más vieja a la más nueva, sin el texto |
| `GET /api/cases/{caseId}/evidences/{evidenceId}` | — | 200 `Evidence`, con `extracted_text` |
| `GET /api/cases/{caseId}/evidences/{evidenceId}/content` | — | 200 el archivo original (descarga, admite rangos) |
| `POST /api/cases/{caseId}/evidences/{evidenceId}/extract` | — | 202: reintenta la extracción |
| `DELETE /api/cases/{caseId}/evidences/{evidenceId}` | — | 204 |

Todos los ven y usan el dueño y los invitados, salvo el borrado (ver abajo).

## Archivos que se aceptan

| Extensión | `type` |
|---|---|
| `.pdf` | `pdf` |
| `.jpg`, `.jpeg`, `.png`, `.webp` | `image` |
| `.docx` | `document` |
| `.txt`, `.zip` (chat exportado de WhatsApp) | `whatsapp` |

- Máximo **50 MB** por archivo y **100 evidencias** por caso.
- El tipo sale de la extensión, y el backend comprueba además los primeros bytes: un PDF
  renombrado a `.png` se rechaza.
- El mismo archivo (mismo contenido) no se puede subir dos veces en el mismo caso.

En el `<input type="file">`:
`accept=".pdf,.jpg,.jpeg,.png,.webp,.docx,.txt,.zip"`.

## Estados

```
uploaded ──► processing ──► processed
                       └──► failed ──(POST .../extract)──► processing
```

| `status` | Qué mostrar | Acciones |
|---|---|---|
| `uploaded` | «En cola» | Borrar. Si se queda así (la extracción no arrancó), **Extraer** con `POST .../extract` |
| `processing` | «Leyendo el documento…», con un indicador | Ninguna (borrar responde 409) |
| `processed` | Listo, con `metadata.pages` | Ver texto, descargar, borrar |
| `failed` | «No se pudo leer» | Reintentar, borrar |

La extracción tarda de segundos a unos minutos. El cambio de estado llega por tiempo real
(`evidence.processed` o `evidence.failed`, ver [07-tiempo-real](07-tiempo-real.md)). Sin conexión
en vivo, recarga la lista cada pocos segundos mientras alguna esté `uploaded` o `processing`.

## Errores

| Endpoint | Errores |
|---|---|
| Subir | 400 `Validation.Required` (`file`), `Validation.FileTooLarge` o `Validation.UnsupportedFileType`; 400 `Evidences.ContentMismatch` (el contenido no es de esa extensión); 400 `Evidences.LimitReached` (100); 409 `Evidences.Duplicate` (`parameters.fileName` es el nombre con el que ya está); 404 `Cases.NotFound` |
| Ver, descargar | 404 `Evidences.NotFound` o `Cases.NotFound`; 500 `Evidences.FileMissing` (el archivo no está en el almacenamiento) |
| Reintentar | 409 `Evidences.InvalidStatus` si está `processing` o `processed` |
| Borrar | 403 `Evidences.CannotDelete`; 409 `Evidences.InvalidStatus` (`processing`) o `Evidences.AnalysisInProgress` (se está analizando el caso) |

Cuando la extracción falla, el evento `evidence.failed` trae uno de estos `error_code`:

- `Evidences.ExtractionFailed`: el archivo está dañado, protegido con contraseña o no se puede
  leer. Reintentar no sirve: hay que subir otro.
- `Evidences.DocumentEngineUnavailable`: el servicio que lee documentos no respondió. Reintentar
  más tarde sí sirve.

## `src/services/evidences.ts`

```ts
import type { Evidence, EvidenceSummary, IdResponse } from "../types/api";
import { api, API_URL } from "./api";

export const listEvidences = (caseId: string) =>
  api<EvidenceSummary[]>(`/api/cases/${caseId}/evidences`);

export const getEvidence = (caseId: string, evidenceId: string) =>
  api<Evidence>(`/api/cases/${caseId}/evidences/${evidenceId}`);

export function uploadEvidence(caseId: string, file: File) {
  const form = new FormData();
  form.append("file", file); // the field must be named "file"
  // No Content-Type: the browser adds multipart/form-data with its boundary.
  return api<IdResponse>(`/api/cases/${caseId}/evidences`, { method: "POST", body: form });
}

export const retryExtraction = (caseId: string, evidenceId: string) =>
  api<void>(`/api/cases/${caseId}/evidences/${evidenceId}/extract`, { method: "POST" });

export const deleteEvidence = (caseId: string, evidenceId: string) =>
  api<void>(`/api/cases/${caseId}/evidences/${evidenceId}`, { method: "DELETE" });

// Plain link for downloading: the cookie travels by itself (same site).
export const evidenceContentUrl = (caseId: string, evidenceId: string) =>
  `${API_URL}/api/cases/${caseId}/evidences/${evidenceId}/content`;

// For previews (<img>, <iframe> of a PDF): the API sends the file as an attachment, so load it as a
// blob and show it through an object URL. Call URL.revokeObjectURL(url) when the viewer closes.
export async function evidencePreviewUrl(caseId: string, evidenceId: string) {
  const response = await fetch(evidenceContentUrl(caseId, evidenceId), { credentials: "include" });
  if (!response.ok) throw new Error(`HTTP ${response.status}`);
  return URL.createObjectURL(await response.blob());
}
```

## Subir varias a la vez

- Sube los archivos uno por uno, o con poca concurrencia (dos o tres), y muestra el resultado de
  cada uno. Un error en uno no cancela los demás.
- `fetch` no informa el avance de la subida. Para una barra de progreso con archivos grandes, usa
  `XMLHttpRequest` (`upload.onprogress`) con `withCredentials = true` y la cabecera
  `X-Evidentia-Client`.
- Tras subir, agrega la evidencia a la lista con `status: "uploaded"` o recarga la lista. El evento
  `evidence.uploaded` también llega a los demás miembros que tienen el caso abierto.

## Borrar

- Pueden borrar **quien la subió** y **el dueño del caso**. Otro invitado recibe 403.
- No se puede mientras el motor la lee (`processing`) ni mientras se analiza el caso.
- Borrar quita el archivo, su texto y su análisis. Los análisis del caso quedan `stale: true`, pero
  conservan las citas a esa evidencia: muéstralas como «evidencia eliminada» (ver
  [06-analisis](06-analisis.md#citas)).
- Después se puede volver a subir el mismo archivo.
- Pide confirmación antes de borrar: no hay papelera.

## Lo que no trae la respuesta

Hoy la evidencia **no** dice quién la subió, cuándo se subió ni por qué falló. Consecuencias:

- Un invitado no puede saber de antemano cuáles puede borrar. Muestra **Borrar** a todos y, si
  llega 403 `Evidences.CannotDelete`, muestra el texto. El dueño puede borrar todas.
- El motivo de un `failed` solo llega en el evento `evidence.failed`. Si la página se recarga, ya no
  se sabe: muestra un texto genérico y el botón **Reintentar**.

`created_at`, `failure_code` y el texto por página (`pages[]`) ya están en
`packages/contracts/evidence.schema.json`: falta que la API los envíe. Quién la subió (o un
`can_delete`) no está en el contrato.
