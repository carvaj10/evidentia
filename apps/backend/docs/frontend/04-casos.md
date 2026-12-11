# 4. Casos

Un **caso** es una disputa. Lo crea una persona (el **dueño**), que puede invitar a otras por
correo. Dueño e invitados ven el caso, suben evidencias y piden el análisis. Solo el dueño edita el
caso e invita.

## Endpoints

| Método y ruta | Cuerpo | Respuesta | Quién |
|---|---|---|---|
| `POST /api/cases` | `CaseRequest` | 200 `{ id }` | Cualquiera con sesión |
| `GET /api/cases?page=1&page_size=20` | — | 200 `PagedList<CaseSummary>`, del más nuevo al más viejo | Sus casos y los compartidos |
| `GET /api/cases/{caseId}` | — | 200 `Case` | Dueño e invitados |
| `PUT /api/cases/{caseId}` | `CaseRequest` | 204 | Solo el dueño |
| `GET /api/cases/{caseId}/members` | — | 200 `CaseMembers` | Dueño e invitados |
| `POST /api/cases/{caseId}/members` | `{ "email": "..." }` | 204 | Solo el dueño |

`page` empieza en 1. `page_size` va de 1 a 100, y por defecto es 20.

## Errores de cada uno

| Endpoint | Errores |
|---|---|
| Crear y editar | 400 `Validation.Required` (`title`) o `Validation.MaxLength` (`title` 200, `description` 4000). Al editar: 403 `Cases.OnlyOwnerCanEdit` y 404 `Cases.NotFound` |
| Listar | 400 `Validation.MustBeGreaterThanOrEqualTo` (`page`) o `Validation.MustBeBetween` (`page_size`) |
| Ver, miembros | 404 `Cases.NotFound` |
| Invitar | 400 `Validation.Required`, `Validation.MaxLength` o `Validation.InvalidEmail`; 400 `Cases.CannotInviteOwner`; 400 `Cases.MemberLimitReached` (50); 403 `Cases.OnlyOwnerCanInvite`; 409 `Cases.AlreadyMember`; 404 `Cases.NotFound` |

## `src/services/cases.ts`

```ts
import type { Case, CaseMembers, CaseRequest, CaseSummary, IdResponse, PagedList } from "../types/api";
import { api } from "./api";

export const listCases = (page = 1, pageSize = 20) =>
  api<PagedList<CaseSummary>>(`/api/cases?page=${page}&page_size=${pageSize}`);

export const getCase = (caseId: string) => api<Case>(`/api/cases/${caseId}`);

export const createCase = (request: CaseRequest) =>
  api<IdResponse>("/api/cases", { method: "POST", body: JSON.stringify(request) });

export const updateCase = (caseId: string, request: CaseRequest) =>
  api<void>(`/api/cases/${caseId}`, { method: "PUT", body: JSON.stringify(request) });

export const getMembers = (caseId: string) => api<CaseMembers>(`/api/cases/${caseId}/members`);

export const inviteMember = (caseId: string, email: string) =>
  api<void>(`/api/cases/${caseId}/members`, { method: "POST", body: JSON.stringify({ email }) });
```

## Reglas para la interfaz

- **Lista**: `is_owner: false` significa «compartido conmigo». Conviene distinguirlo (una etiqueta
  o una pestaña aparte).
- **Detalle**: `GET /api/cases/{id}` no dice si eres el dueño. Para mostrar **Editar** e
  **Invitar**, usa `can_invite` de `GET .../members` (solo el dueño lo tiene en `true`), o el
  `is_owner` que ya traía la lista.
- **Editar** reemplaza el título y la descripción completos. Envía los dos aunque solo cambie uno.
  Una descripción `null` o en blanco la borra.
- **Cambiar la descripción deja desactualizados** (`stale: true`) los análisis del caso, porque
  pueden citar el texto anterior. Después de editar, recarga los análisis y ofrece «Analizar de
  nuevo».
- **Invitar**: la persona no necesita cuenta previa. Verá el caso cuando entre con **esa** cuenta
  de Google. No recibe correo: avísale por tu cuenta.
- **404** en el detalle: el caso no existe o ya no tienes acceso. Vuelve a la lista.
- El **estado** (`status`) hoy siempre es `draft`: muéstralo, pero sin acciones.
- Editar o invitar **no emite eventos en vivo**: recarga el caso o los miembros después de tu propia
  acción. Los demás lo verán al recargar.
