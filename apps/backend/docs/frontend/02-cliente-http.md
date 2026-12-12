# 2. Cliente HTTP y errores

Toda llamada a la API pasa por una sola función, `api()`. Así la cookie, la cabecera anti-CSRF y
los errores se resuelven en un único lugar.

## `src/services/api.ts`

```ts
import type { ApiError, ErrorCatalog } from "../types/api";

export const API_URL: string = import.meta.env.VITE_API_URL;
const UNSAFE_METHODS = ["POST", "PUT", "PATCH", "DELETE"];

export class ApiRequestError extends Error {
  constructor(
    public status: number,
    public errors: ApiError[],
    public traceId?: string,
  ) {
    super(errors[0]?.code ?? `HTTP ${status}`);
  }

  has(code: string) {
    return this.errors.some((e) => e.code === code);
  }
}

export async function api<T>(path: string, init: RequestInit = {}): Promise<T> {
  const method = (init.method ?? "GET").toUpperCase();
  const headers = new Headers(init.headers);

  // FormData sets its own multipart Content-Type (with the boundary): never override it.
  if (init.body && !(init.body instanceof FormData) && !headers.has("Content-Type")) {
    headers.set("Content-Type", "application/json");
  }
  // CSRF guard: the backend rejects unsafe requests without it (400 Security.ClientHeaderRequired).
  if (UNSAFE_METHODS.includes(method)) headers.set("X-Evidentia-Client", "web");

  const response = await fetch(`${API_URL}${path}`, {
    ...init,
    method,
    headers,
    credentials: "include", // sends the httpOnly session cookie
  });

  if (response.status === 204) return undefined as T;

  const body = await response.json().catch(() => null);
  if (!response.ok) {
    throw new ApiRequestError(response.status, body?.errors ?? [], body?.trace_id);
  }
  return body as T;
}
```

Ejemplos:

```ts
const cases = await api<PagedList<CaseSummary>>("/api/cases?page=1&page_size=20");
const { id } = await api<IdResponse>("/api/cases", {
  method: "POST",
  body: JSON.stringify({ title, description }),
});
await api<void>(`/api/cases/${caseId}`, { method: "PUT", body: JSON.stringify({ title, description }) });
```

## La forma de un error

Todo error, de 400 a 500, llega así:

```json
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.8",
  "title": "Evidences.Duplicate",
  "status": 409,
  "errors": [
    { "code": "Evidences.Duplicate", "type": "conflict", "parameters": { "fileName": "factura.pdf" } }
  ],
  "trace_id": "00-cd470e2a595c771e0ec8d7bd3fa6b046-306270b07b6ffd2f-00"
}
```

- Lee siempre `errors[]`. Un error de negocio trae un elemento. Uno de validación trae uno por cada
  campo inválido.
- En los de validación, `parameters.field` es el nombre del campo tal como lo enviaste (`title`,
  `description`, `email`, `file`, `page_size`). Úsalo para pintar el error junto al campo.
- Decide con `code`, nunca con el texto ni con `title`.

## El texto: `GET /api/error-catalog`

El texto ES/EN de cada `code` está en el catálogo. Es público, así que se puede cargar antes del
inicio de sesión. Cárgalo una vez y guárdalo en memoria:

```json
{
  "Evidences.Duplicate": {
    "type": "conflict",
    "es": "Este archivo ya está en el caso, con el nombre {fileName}",
    "en": "This file is already in the case, named {fileName}"
  }
}
```

```ts
// src/services/errors.ts
import type { ApiError, ErrorCatalog } from "../types/api";
import { api, ApiRequestError } from "./api";

let catalog: Promise<ErrorCatalog> | null = null;

export function loadErrorCatalog() {
  catalog ??= api<ErrorCatalog>("/api/error-catalog");
  return catalog;
}

export async function errorMessage(error: unknown, lang: "es" | "en" = "es"): Promise<string> {
  const fallback = lang === "es" ? "Algo salió mal. Inténtalo de nuevo." : "Something went wrong. Try again.";
  if (!(error instanceof ApiRequestError) || error.errors.length === 0) return fallback;

  const texts = await loadErrorCatalog().catch(() => ({}) as ErrorCatalog);
  return error.errors.map((e) => format(texts[e.code]?.[lang], e) ?? fallback).join("\n");
}

// "{fileName}" -> parameters.fileName
function format(template: string | undefined, error: ApiError) {
  return template?.replace(/\{(\w+)\}/g, (_, key) => String(error.parameters[key] ?? `{${key}}`));
}
```

## Qué hacer según el código HTTP

| HTTP | Qué significa | Qué hacer |
|---|---|---|
| 400 `validation` | Campos inválidos | Muestra cada error junto a su campo (`parameters.field`) |
| 400 `problem` | Una regla de negocio (por ejemplo, el límite de evidencias) | Muestra el texto del catálogo |
| 401 | No hay sesión o expiró | Vuelve a la pantalla de inicio de sesión |
| 403 | Ves el caso, pero no puedes hacer eso (no eres el dueño) | Muestra el texto y oculta esa acción |
| 404 | No existe o no tienes acceso | Trátalo como «no existe»: vuelve a la lista |
| 409 | El estado no lo permite (por ejemplo, ya se está analizando) | Muestra el texto y recarga el recurso |
| 500 | Falla del servidor o de un servicio externo | Mensaje genérico, con `trace_id` para soporte |

Un 401 en cualquier llamada se puede atender en un solo lugar: envuelve `api()` o captura
`ApiRequestError` con `status === 401` en el manejador global y limpia el usuario actual.

## Validaciones que conviene repetir en el formulario

El backend valida todo. Repetir estas en el frontend evita viajes inútiles:

| Campo | Regla |
|---|---|
| Título del caso | Obligatorio, máximo 200 caracteres |
| Descripción del caso | Opcional, máximo 4000 caracteres |
| Correo para invitar | Obligatorio, formato de correo |
| Archivo de evidencia | Máximo 50 MB. Extensiones: `.pdf`, `.jpg`, `.jpeg`, `.png`, `.webp`, `.docx`, `.txt`, `.zip` |
| `page_size` | Entre 1 y 100 |
