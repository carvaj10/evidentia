# Guía del backend para el frontend

Cómo consumir la API de Evidentia desde `apps/frontend` (React + TypeScript + Vite). Todo lo que
dice esta guía está probado contra el backend actual. Si algo no coincide, manda el OpenAPI de la
API (`http://localhost:8000/docs`) y avisa al equipo de backend.

## Orden de lectura

| # | Documento | Para qué |
|---|---|---|
| 1 | [Tipos](01-tipos.md) | `src/types/api.ts`: todas las respuestas, listas para copiar |
| 2 | [Cliente HTTP y errores](02-cliente-http.md) | `src/services/api.ts`: cookie, cabecera anti-CSRF, errores con su texto ES/EN |
| 3 | [Sesión y roles](03-sesion.md) | Iniciar sesión con Google, saber quién está conectado, rol `team` y estadísticas |
| 4 | [Casos](04-casos.md) | Crear, listar, ver, editar e invitar |
| 5 | [Evidencias](05-evidencias.md) | Subir, ver su estado, descargar, reintentar y borrar |
| 6 | [Análisis con IA](06-analisis.md) | Pedir el análisis, mostrar el avance y pintar hallazgos, cronología y citas |
| 7 | [Tiempo real](07-tiempo-real.md) | SignalR: qué evento llega y qué recargar con cada uno |

La configuración de Google (el cliente OAuth y el botón) está en
[`../auth-google.md`](../auth-google.md).

## Reglas que aplican a todo

- **Base URL:** `VITE_API_URL` (en local, `http://localhost:8000`). Todo cuelga de `/api`, y el
  tiempo real de `/hubs/cases`.
- **Sesión por cookie httpOnly.** Toda petición va con `credentials: "include"`. No hay token que
  guardar: nada de `localStorage`.
- **Anti-CSRF:** todo `POST`, `PUT`, `PATCH` o `DELETE` lleva la cabecera `X-Evidentia-Client`
  (con cualquier valor, por ejemplo `web`). Sin ella, la API responde 400
  `Security.ClientHeaderRequired`.
- **JSON en snake_case** (`case_id`, `created_at`), igual que `packages/contracts/`. Los enums
  viajan como texto en minúsculas (`"processed"`, `"team"`).
- **Fechas** en ISO 8601 UTC (`2026-12-11T15:04:05.123Z`). Conviértelas a la hora local solo al
  mostrarlas.
- **Ids**: UUID en texto.
- **Errores**: siempre Problem Details con un arreglo `errors[]`. El texto no viene en la
  respuesta: se busca el `code` en `GET /api/error-catalog` (ver el [cliente HTTP](02-cliente-http.md)).
- **Privado por defecto:** todo endpoint, salvo el inicio de sesión y el catálogo de errores, exige
  sesión. Un 401 significa que la sesión expiró (8 horas sin uso): vuelve a la pantalla de inicio.
- **Un caso ajeno responde 404**, igual que uno que no existe: trátalo como «no existe».
- **Los eventos en tiempo real solo avisan.** Al recibirlos, se recarga por REST lo que cambió.

## Dónde va cada cosa en `apps/frontend`

| Carpeta | Qué poner, según esta guía |
|---|---|
| `src/types/api.ts` | Los tipos de [01-tipos](01-tipos.md) |
| `src/services/api.ts` | `api()`, `ApiRequestError` y el catálogo de errores ([02](02-cliente-http.md)) |
| `src/services/cases.ts`, `evidences.ts`, `analyses.ts` | Una función por endpoint ([04](04-casos.md), [05](05-evidencias.md), [06](06-analisis.md)) |
| `src/services/realtime.ts` | La conexión SignalR ([07](07-tiempo-real.md)) |
| `src/hooks/useCaseEvents.ts` | Unirse al caso y recargar al recibir eventos ([07](07-tiempo-real.md)) |
| `src/features/cases/` | Lista, creación, edición e invitaciones |
| `src/features/evidences/` | Subida, estado, visor y borrado |
| `src/features/agents/` | Botón «Analizar», avance y resultados por agente |
| `src/features/timeline/` | `timeline[]` de los análisis |
| `src/features/negotiation/` | El análisis del agente `negotiator` |
| `src/features/reports/` | Todavía no hay API (ver abajo) |

## Variables del frontend

| Variable | Ejemplo en local |
|---|---|
| `VITE_API_URL` | `http://localhost:8000` |
| `VITE_GOOGLE_CLIENT_ID` | El mismo `Identity:Google:ClientId` del backend |

El frontend y la API deben estar en el **mismo sitio** (por ejemplo `localhost:3000` y
`localhost:8000`, o `app.dominio.com` y `api.dominio.com`), y el origen del frontend debe estar en
`Cors:AllowedOrigins` del backend. Si no, la cookie no viaja.

## Lo que el backend todavía no tiene

| Falta | Qué hacer mientras tanto |
|---|---|
| **Informes** (`Reports`) | No hay endpoints. Deja la vista de informes con datos simulados. |
| **Cambiar el estado del caso** | Todo caso sale en `draft`. Muestra el estado, pero sin acciones. |
| **Quitar una invitación o transferir un caso** | No existe en la API. |
| `is_owner` en el detalle de un caso | Úsalo de la lista (`GET /api/cases`) o usa `can_invite` de `GET .../members` (solo el dueño lo tiene en `true`). |
| Cuándo se subió una evidencia, por qué falló y su texto por página | Están en el contrato, pero la API aún no los envía. Ver [05-evidencias](05-evidencias.md#lo-que-no-trae-la-respuesta). |
| Quién subió una evidencia | No está ni en el contrato. Ver [05-evidencias](05-evidencias.md#lo-que-no-trae-la-respuesta). |
| Eventos en vivo al editar un caso o al invitar | No hay. Recarga después de tu propia acción. |

Si alguno de estos huecos bloquea una pantalla, pídelo al backend: varios son un campo más en una
respuesta.
