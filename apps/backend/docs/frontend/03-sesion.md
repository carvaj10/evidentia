# 3. Sesión y roles

El paso a paso para crear el cliente de Google, cargar su librería y pintar el botón está en
[`../auth-google.md`](../auth-google.md#3-frontend-react). Aquí está el resumen de la API.

## Endpoints

| Método y ruta | Cuerpo | Respuesta | Errores |
|---|---|---|---|
| `POST /api/auth/google` | `{ "credential": "<ID token de Google>" }` | 200 `CurrentUser` y la cookie de sesión | 400 `Validation.Required`; 401 `Identity.InvalidGoogleToken` o `Identity.EmailNotVerified`; 500 `Identity.GoogleUnavailable` o `Identity.GoogleSignInNotConfigured` |
| `GET /api/auth/me` | — | 200 `CurrentUser` | 401 sin sesión |
| `POST /api/auth/logout` | — | 204 (borra la cookie) | — |

## Flujo

1. Al arrancar la app, llama a `GET /api/auth/me`:
   - 200 → hay sesión: guarda el `CurrentUser` en el estado global (`src/stores/`);
   - 401 → muestra la pantalla de inicio de sesión.
2. El botón de Google entrega un `credential` (el ID token). Envíalo **de inmediato** a
   `POST /api/auth/google`, sin guardarlo. La respuesta ya es el `CurrentUser`.
3. Para salir: `POST /api/auth/logout` y después
   `google.accounts.id.disableAutoSelect()`, para que Google no vuelva a entrar solo.
4. Si cualquier llamada responde 401, la sesión expiró (dura 8 horas y se renueva con el uso):
   limpia el usuario y vuelve al inicio de sesión.

```ts
// src/services/session.ts
import type { CurrentUser } from "../types/api";
import { api, ApiRequestError } from "./api";

export async function loadCurrentUser(): Promise<CurrentUser | null> {
  try {
    return await api<CurrentUser>("/api/auth/me");
  } catch (error) {
    if (error instanceof ApiRequestError && error.status === 401) return null;
    throw error;
  }
}

export const signIn = (credential: string) =>
  api<CurrentUser>("/api/auth/google", { method: "POST", body: JSON.stringify({ credential }) });

export async function signOut() {
  await api<void>("/api/auth/logout", { method: "POST" });
  window.google?.accounts.id.disableAutoSelect();
}
```

## Roles

| `role` | Quién | Qué ve |
|---|---|---|
| `client` | Cualquier cuenta de Google con el correo verificado | Sus casos y los que le compartieron |
| `team` | Los correos del equipo de Evidentia (configurados en el backend) | Lo mismo, más las estadísticas |

El rol se calcula en cada petición. Si alguien sale del equipo, `GET /api/auth/me` lo devuelve
como `client` desde la siguiente llamada.

## Estadísticas (solo `team`)

Muestra el menú solo si `user.role === "team"`. Un `client` recibe 403 `Security.Forbidden`.

| Método y ruta | Respuesta |
|---|---|
| `GET /api/statistics/cases` | `CaseStatistics`: total de casos, casos del último mes, usuarios con casos, invitaciones y casos por estado |
| `GET /api/statistics/users` | `UserStatistics`: usuarios por rol, nuevos en 30 días y activos en 7 días |

El equipo ve solo agregados: ningún endpoint le muestra el contenido de los casos de otros.

## En local, sin Google

Si el backend tiene activo `Identity:DevSignIn:Enabled` (solo en desarrollo), se puede entrar con
`credential: "dev:ana@example.com"`. Un campo de correo que envíe `dev:${email}` al mismo endpoint,
visible solo cuando `import.meta.env.DEV` sea verdadero, permite probar con varias personas sin
cuentas de Google. Con un correo del equipo se entra como `team`.
