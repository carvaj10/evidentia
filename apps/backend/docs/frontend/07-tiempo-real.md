# 7. Tiempo real

El backend avisa por **SignalR** cuando algo cambia en un caso: una evidencia se procesó, el
análisis avanzó o terminó. Son avisos: no traen el recurso completo. Al recibirlos, se recarga por
REST lo que cambió.

```bash
npm i @microsoft/signalr
```

## Protocolo

| Pieza | Valor |
|---|---|
| URL | `${VITE_API_URL}/hubs/cases` |
| Sesión | La cookie, con `withCredentials: true`. Sin sesión, la conexión falla con 401 |
| Anti-CSRF | Cabecera `X-Evidentia-Client` (la negociación es un POST) |
| Entrar a un caso | `invoke("JoinCase", caseId)`. Si no tienes acceso, falla con un error que contiene `Cases.NotFound` |
| Salir de un caso | `invoke("LeaveCase", caseId)` |
| Recibir | `on("ReceiveCaseEvent", (event: CaseEvent) => ...)` |

Cada evento llega así:

```json
{
  "type": "evidence.processed",
  "case_id": "0193f6a2-...",
  "timestamp": "2026-12-11T15:04:05.123Z",
  "payload": { "evidence_id": "0193f6a3-...", "pages": 12 }
}
```

## Eventos y qué recargar

| `type` | Cuándo | `payload` | Qué hacer |
|---|---|---|---|
| `evidence.uploaded` | Alguien subió una evidencia | `evidence_id` | Recargar evidencias |
| `evidence.processed` | Se extrajo su texto | `evidence_id`, `pages` | Recargar evidencias y análisis (los del caso pueden quedar `stale`) |
| `evidence.failed` | La extracción falló | `evidence_id`, `error_code` | Recargar evidencias y avisar con el texto de `error_code` (también queda en `failure_code`) |
| `evidence.deleted` | Alguien borró una evidencia | `evidence_id` | Quitarla de la lista; recargar análisis |
| `agent.progress` | El análisis avanzó | `run_id`, `step`, `done`, `total` | Actualizar la barra de avance |
| `evidence.analyzed` | Una evidencia tiene su análisis | `analysis_id`, `evidence_id` | Recargar análisis |
| `analysis.completed` | La corrida terminó bien | `run_id` | Recargar análisis |
| `analysis.failed` | La corrida falló | `run_id`, `error_code` | Recargar análisis y mostrar el texto de `error_code` |

Lo que **no** emite eventos: editar el caso, invitar y crear casos. `agent.started`,
`agent.completed` y `report.ready` están en el contrato, pero el backend todavía no los envía.

## Tres reglas

1. **El orden no está garantizado.** Un `agent.progress` puede llegar después de
   `analysis.completed`. No armes estado con los eventos: recarga por REST, que siempre tiene la
   verdad. Para la barra de avance, usa `latest_run` o quédate con el `done` más alto de la corrida.
2. **Un cliente desconectado pierde los eventos.** Al reconectar, vuelve a entrar a los casos
   (`JoinCase`) y recarga todo lo que muestras.
3. **Agrupa las recargas.** Un análisis puede emitir decenas de eventos seguidos: espera unos
   300 ms y recarga una sola vez.

## `src/services/realtime.ts`

Una sola conexión para toda la app. Cada pantalla se suscribe a los casos que muestra.

```ts
import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from "@microsoft/signalr";
import type { CaseEvent } from "../types/api";
import { API_URL } from "./api";

export type CaseSubscriber = {
  onEvent: (event: CaseEvent) => void;
  onResync: () => void; // reconnected after missing events: reload everything by REST
};

const subscribers = new Map<string, Set<CaseSubscriber>>(); // caseId -> subscribers
let connection: HubConnection | null = null;
let starting: Promise<void> | null = null;

function getConnection() {
  if (connection) return connection;

  const hub = new HubConnectionBuilder()
    .withUrl(`${API_URL}/hubs/cases`, {
      withCredentials: true, // session cookie
      headers: { "X-Evidentia-Client": "web" }, // negotiate is a POST
    })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Warning)
    .build();

  hub.on("ReceiveCaseEvent", (event: CaseEvent) =>
    subscribers.get(event.case_id)?.forEach((s) => s.onEvent(event)),
  );

  // Groups do not survive a reconnection: join every open case again, then resync.
  hub.onreconnected(async () => {
    for (const caseId of subscribers.keys()) await hub.invoke("JoinCase", caseId);
    subscribers.forEach((set) => set.forEach((s) => s.onResync()));
  });

  return (connection = hub);
}

async function join(caseId: string) {
  try {
    const hub = getConnection();
    if (hub.state === HubConnectionState.Disconnected) {
      starting ??= hub.start().finally(() => (starting = null));
    }
    if (starting) await starting;
    if (subscribers.has(caseId)) await hub.invoke("JoinCase", caseId);
  } catch (error) {
    // The screen still works by REST; poll while something is in progress.
    console.warn("Real time unavailable for case", caseId, error);
  }
}

export function subscribeToCase(caseId: string, subscriber: CaseSubscriber): () => void {
  const existing = subscribers.get(caseId);
  const set = existing ?? new Set<CaseSubscriber>();
  set.add(subscriber);
  if (!existing) {
    subscribers.set(caseId, set);
    void join(caseId);
  }

  return () => {
    set.delete(subscriber);
    if (set.size > 0) return;
    subscribers.delete(caseId);
    if (connection?.state === HubConnectionState.Connected) void connection.invoke("LeaveCase", caseId);
  };
}

// On sign-out: the next user starts a new connection with their own cookie.
export async function stopRealtime() {
  subscribers.clear();
  await connection?.stop();
  connection = null;
}
```

## `src/hooks/useCaseEvents.ts`

```ts
import { useEffect, useRef } from "react";
import type { CaseEvent } from "../types/api";
import { subscribeToCase } from "../services/realtime";

export function useCaseEvents(
  caseId: string,
  onEvent: (event: CaseEvent) => void,
  onResync: () => void,
) {
  const handlers = useRef({ onEvent, onResync });
  handlers.current = { onEvent, onResync };

  useEffect(
    () =>
      subscribeToCase(caseId, {
        onEvent: (event) => handlers.current.onEvent(event),
        onResync: () => handlers.current.onResync(),
      }),
    [caseId],
  );
}
```

## Uso en el detalle de un caso

```tsx
const reload = useDebouncedCallback(async (what: { evidences?: boolean; analyses?: boolean }) => {
  if (what.evidences) setEvidences(await listEvidences(caseId));
  if (what.analyses) setAnalyses(await getAnalyses(caseId));
}, 300); // any debounce helper: several events in a row -> one reload

useCaseEvents(
  caseId,
  (event) => {
    switch (event.type) {
      case "evidence.uploaded":
        reload({ evidences: true });
        break;
      case "evidence.processed":
      case "evidence.deleted":
        reload({ evidences: true, analyses: true });
        break;
      case "evidence.failed":
        reload({ evidences: true });
        notify(event.payload.error_code); // text from the error catalog
        break;
      case "agent.progress":
        setProgress((p) => (p?.run_id === event.payload.run_id && p.done > event.payload.done ? p : event.payload));
        break;
      case "evidence.analyzed":
      case "analysis.completed":
        reload({ analyses: true });
        break;
      case "analysis.failed":
        reload({ analyses: true });
        notify(event.payload.error_code);
        break;
    }
  },
  () => reload({ evidences: true, analyses: true }),
);
```

## Si no hay conexión en vivo

La app debe funcionar sin SignalR, solo más lenta en enterarse. Si la conexión falla o se cierra
del todo (`onclose`, cuando `withAutomaticReconnect` se rinde), recarga por REST cada pocos
segundos solo mientras haya algo en curso:

- evidencias en `uploaded` o `processing`: `GET .../evidences` cada 3 a 5 segundos;
- una corrida activa (ver `isRunActive` en [06-analisis](06-analisis.md)): `GET .../analyses` cada
  3 a 5 segundos.

## Despliegue

Detrás de un proxy (Nginx, Traefik), la ruta `/hubs/cases` necesita los WebSockets habilitados
(`Upgrade` y `Connection`). Sin ellos, SignalR cae a SSE o long polling: funciona, pero con más
latencia.
