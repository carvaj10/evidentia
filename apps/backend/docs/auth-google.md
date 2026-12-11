# Inicio de sesión con Google

Evidentia usa **Sign in with Google**. Puede entrar cualquier persona con una cuenta de Google,
incluidas las de Gmail personal.

```
Navegador ──botón de Google──► Google ──credential (ID token)──► Navegador
Navegador ──POST /api/auth/google { credential }──► Backend: valida el token con Google,
                                                      crea o actualiza el usuario y
                                                      responde con la cookie de sesión
Navegador ──fetch(credentials: "include")──► Backend (REST y SignalR)
```

- La sesión es una cookie **httpOnly** (`evidentia_session`). JavaScript no la ve, así que el
  frontend no guarda tokens en `localStorage`.
- Hay dos roles:
  - `client`: crea casos, ve los suyos y los que le compartieron, e invita a otras personas a sus
    casos;
  - `team`: los correos de `Identity:TeamEmails`. Además de lo anterior, ven las estadísticas.
- Solo hace falta el **ID de cliente**. El secreto del cliente no se usa, y no debe guardarse en
  ningún lado.

---

## 1. Crear el cliente OAuth en Google Cloud

Lo hace una sola vez alguien del equipo. Toma unos 10 minutos.

> **Antes de empezar**, usa una cuenta de Google del equipo o de la empresa, no una personal. Quien
> crea el proyecto queda como dueño. En el paso 8 agregas a otra persona como propietaria, para que
> el acceso no dependa de una sola cuenta.
>
> La consola puede estar en inglés o en español; abajo van los dos nombres. Google cambia el diseño
> de vez en cuando: si algo no coincide, guíate por los enlaces directos.

### Paso 1. Crear el proyecto

1. Entra a <https://console.cloud.google.com/> con la cuenta elegida y acepta los términos si los
   pide.
2. Arriba a la izquierda, abre el **selector de proyectos** y elige **New project** (Proyecto
   nuevo).
3. Escribe el nombre `Evidentia`. En "Location" (Ubicación) puede quedar "No organization" (Sin
   organización).
4. Pulsa **Create** (Crear) y espera a que el proyecto quede seleccionado arriba.

No hace falta activar la facturación: el inicio de sesión con Google no tiene costo.

### Paso 2. Registrar la aplicación (Google Auth Platform)

1. Abre <https://console.cloud.google.com/auth/overview>, con el proyecto `Evidentia`
   seleccionado.
2. Pulsa **Get started** (Comenzar).
3. Completa el asistente:

   | Sección | Qué poner |
   |---|---|
   | **App information** (Información de la aplicación) | Nombre: `Evidentia`. Correo de asistencia: el del equipo. |
   | **Audience** (Público) | **External** (Externo), porque entra cualquier cuenta de Google. *Internal* limitaría el acceso a una organización de Workspace. |
   | **Contact information** (Información de contacto) | Los correos que recibirán avisos de Google sobre el proyecto. |
   | **Finish** (Finalizar) | Acepta la política de datos de usuario y pulsa **Create** (Crear). |

### Paso 3. Revisar Data Access (Acceso a los datos)

**No agregues nada.** Evidentia solo usa `openid`, `email` y `profile`, que son los permisos por
defecto y no son sensibles. Por eso no se necesita la verificación de permisos de Google.

### Paso 4. Crear el cliente web

1. Ve a **Clients** (Clientes): <https://console.cloud.google.com/auth/clients>.
2. Pulsa **Create client** (Crear cliente).
3. En **Application type** (Tipo de aplicación), elige **Web application** (Aplicación web).
4. En **Name** pon `Evidentia Web`. Solo se ve en la consola.
5. En **Authorized JavaScript origins** (Orígenes autorizados de JavaScript), agrega una fila por
   cada origen desde el que se abre el frontend:

   | Origen | Para qué |
   |---|---|
   | `http://localhost` | Requerido por Google para probar en local |
   | `http://localhost:3000` | Frontend en Docker (`make up`) |
   | `http://localhost:5173` | Frontend con `npm run dev` (puerto por defecto de Vite) |
   | `https://app.tu-dominio.com` | Producción, cuando exista. Siempre con HTTPS |

   Cada origen es solo esquema, dominio y puerto: sin `/` final, sin rutas y sin comodines.

6. **Deja vacío Authorized redirect URIs** (URIs de redireccionamiento autorizados). El botón de
   Google devuelve el token por JavaScript, sin redirección.
7. Pulsa **Create** (Crear).

### Paso 5. Copiar el ID de cliente

Google muestra el **Client ID** (ID de cliente), con esta forma:

```
123456789012-abc123def456ghi789.apps.googleusercontent.com
```

Cópialo. **Ignora el Client secret** (Secreto del cliente): Evidentia no lo usa. No lo pegues en
el repositorio, en `.env` ni en un chat.

El ID de cliente **no es secreto**: va en el frontend y cualquiera lo puede ver en el navegador.

> Los cambios en los orígenes tardan **entre 5 minutos y unas horas** en aplicarse. Si al probar
> ves `origin_mismatch`, espera un poco antes de cambiar nada.

### Paso 6. Decidir el estado de publicación

En **Audience** (Público) verás **Publishing status: Testing** (Estado: Prueba).

- **Para desarrollo**, puede quedarse en *Testing*. Si Google bloquea a alguien con "acceso
  denegado" o "la app no está verificada", agrégalo en **Test users** (Usuarios de prueba), con un
  máximo de 100.
- **Para producción**, pulsa **Publish app** (Publicar aplicación). Con solo `openid`, `email` y
  `profile`, no hace falta la revisión de permisos de Google.

### Paso 7. Preparar producción (cuando haya dominio)

En **Branding** (Desarrollo de la marca):

1. En **Authorized domains** (Dominios autorizados), agrega el dominio de producción, por ejemplo
   `tu-dominio.com`.
2. Agrega los enlaces a la **página principal** y a la **política de privacidad**. Google los exige
   para una app externa en producción.
3. Opcional: sube un logo cuadrado (120×120 px, máximo 1 MB) y pide la **verificación de la
   marca**. Sin ella, la ventana de Google muestra el dominio en vez del nombre y el logo de
   Evidentia. La verificación no bloquea el inicio de sesión.
4. En **Clients**, agrega el origen `https://app.tu-dominio.com` al cliente web.

### Paso 8. Compartir el acceso al proyecto

1. Ve a **IAM y administración → IAM**: <https://console.cloud.google.com/iam-admin/iam>.
2. Pulsa **Grant access** (Otorgar acceso).
3. Pon el correo de otra persona del equipo y asígnale el rol **Owner** (Propietario).
4. Pulsa **Save** (Guardar).

---

## 2. Configurar Evidentia

En tu `src/API/Evidentia.Api/appsettings.Development.json`, que no se sube al repositorio:

```json
{
  "Identity": {
    "Google": { "ClientId": "123456789012-abc123def456ghi789.apps.googleusercontent.com" },
    "TeamEmails": [ "ana@evidentia.com,luis@evidentia.com" ],
    "DevSignIn": { "Enabled": false }
  }
}
```

En Staging y Production van como variables de entorno: `Identity__Google__ClientId`,
`Identity__TeamEmails__0` e `Identity__DevSignIn__Enabled`.

El frontend usa **el mismo** ID para dibujar el botón de Google (`VITE_GOOGLE_CLIENT_ID`). Los dos
deben ser idénticos: si no, el backend rechaza el token con `Identity.InvalidGoogleToken`.

> Con `docker compose` (el de `apps/backend`), la API lee este mismo archivo: compose lo monta en
> el contenedor. Después de cambiarlo, `docker compose restart api`.

| Clave | Qué hace |
|---|---|
| `Identity:Google:ClientId` | ID del cliente web del paso 5. Si falta, `POST /api/auth/google` responde 500 `Identity.GoogleSignInNotConfigured`. |
| `Identity:TeamEmails` | Correos con el rol `team`. Cada entrada puede llevar varios, separados por comas. Mayúsculas y minúsculas dan igual. Las sesiones abiertas toman el rol nuevo en la siguiente petición. |
| `Identity:DevSignIn:Enabled` | `true` solo en local: acepta `dev:correo@ejemplo.com` como credencial, sin Google (ver la sección 4). **La API no arranca si está activo en producción.** |

---

## 3. Frontend (React)

### 3.1 Cargar la librería de Google

En `apps/frontend/index.html`, dentro de `<head>`:

```html
<script src="https://accounts.google.com/gsi/client" async></script>
```

Si más adelante se agrega una política de seguridad de contenido (CSP), debe permitir lo
siguiente:

- `https://accounts.google.com/gsi/client` en `script-src`;
- `https://accounts.google.com/gsi/` en `frame-src` y en `connect-src`;
- `https://accounts.google.com/gsi/style` en `style-src`.

Si se configura `Cross-Origin-Opener-Policy`, usa `same-origin-allow-popups`.

### 3.2 Un solo cliente HTTP

La versión completa, con el texto de los errores y el resto de la API, está en
[`frontend/02-cliente-http.md`](frontend/02-cliente-http.md).

Toda llamada al backend pasa por esta función. Hace tres cosas:

- envía la cookie;
- agrega la cabecera anti-CSRF en los métodos que cambian datos;
- convierte los errores a `errors[]`.

```ts
// src/services/api.ts
const API_URL = import.meta.env.VITE_API_URL;
const UNSAFE_METHODS = ["POST", "PUT", "PATCH", "DELETE"];

export type ApiError = { code: string; type: string; parameters: Record<string, unknown> };

export class ApiRequestError extends Error {
  constructor(public status: number, public errors: ApiError[]) {
    super(errors[0]?.code ?? `HTTP ${status}`);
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
  if (!response.ok) throw new ApiRequestError(response.status, body?.errors ?? []);
  return body as T;
}
```

Para mostrar un error, busca `errors[0].code` en `GET /api/error-catalog` (público, con textos
ES/EN) y reemplaza los `{placeholders}` con `errors[0].parameters`.

### 3.3 El botón de Google

```tsx
// src/features/auth/GoogleSignInButton.tsx
import { useEffect, useRef } from "react";
import { api } from "../../services/api";

export type CurrentUser = {
  id: string;
  email: string;
  name: string;
  picture_url: string | null;
  role: "client" | "team";
};

declare global {
  interface Window { google?: any } // or: npm i -D @types/google.accounts
}

export function GoogleSignInButton({ onSignedIn }: { onSignedIn: (user: CurrentUser) => void }) {
  const container = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const render = () => {
      window.google.accounts.id.initialize({
        client_id: import.meta.env.VITE_GOOGLE_CLIENT_ID,
        // Google calls this with { credential: "<ID token>" }; the backend turns it into a session.
        callback: async ({ credential }: { credential: string }) => {
          const user = await api<CurrentUser>("/api/auth/google", {
            method: "POST",
            body: JSON.stringify({ credential }),
          });
          onSignedIn(user);
        },
      });
      window.google.accounts.id.renderButton(container.current, {
        theme: "outline",
        size: "large",
        text: "signin_with",
        locale: "es",
      });
    };

    // The script loads async: wait for it if it is not there yet.
    if (window.google?.accounts?.id) render();
    else {
      const timer = setInterval(() => {
        if (window.google?.accounts?.id) { clearInterval(timer); render(); }
      }, 100);
      return () => clearInterval(timer);
    }
  }, [onSignedIn]);

  return <div ref={container} />;
}
```

### 3.4 Saber quién está conectado

Al cargar la app, pregunta al backend. No guardes nada en `localStorage`: la cookie es la sesión.

```ts
// src/features/auth/session.ts
import { api, ApiRequestError } from "../../services/api";
import type { CurrentUser } from "./GoogleSignInButton";

export async function loadCurrentUser(): Promise<CurrentUser | null> {
  try {
    return await api<CurrentUser>("/api/auth/me");
  } catch (error) {
    if (error instanceof ApiRequestError && error.status === 401) return null; // show the sign-in screen
    throw error;
  }
}

export async function signOut() {
  await api<void>("/api/auth/logout", { method: "POST" });
  window.google?.accounts.id.disableAutoSelect(); // don't sign back in automatically
}
```

- `user === null` → pantalla de inicio de sesión con `<GoogleSignInButton />`.
- `user.role === "team"` → muestra el menú de estadísticas (`GET /api/statistics/cases` y
  `GET /api/statistics/users`).
- Si cualquier llamada responde **401**, la sesión expiró (8 horas sin uso): vuelve a la pantalla de
  inicio de sesión.

### 3.5 Casos e invitaciones

```ts
await api<{ id: string }>("/api/cases", { method: "POST", body: JSON.stringify({ title, description }) });
await api("/api/cases?page=1&page_size=20");              // items[].is_owner: false = shared with me
await api(`/api/cases/${caseId}/members`);                 // { owner_email, can_invite, members[] }
await api(`/api/cases/${caseId}/members`, { method: "POST", body: JSON.stringify({ email }) });
```

- Muestra el botón **Invitar** solo si `can_invite` es `true`, es decir, si eres el dueño.
- La persona invitada no necesita cuenta previa: verá el caso cuando entre con **esa** cuenta de
  Google.
- Un caso ajeno responde **404**: trátalo como "no existe".

### 3.6 Tiempo real (SignalR)

```ts
import { HubConnectionBuilder } from "@microsoft/signalr";

const connection = new HubConnectionBuilder()
  .withUrl(`${import.meta.env.VITE_API_URL}/hubs/cases`, {
    withCredentials: true,                        // session cookie
    headers: { "X-Evidentia-Client": "web" },     // negotiate is a POST
  })
  .withAutomaticReconnect()
  .build();

connection.on("ReceiveCaseEvent", (event) => { /* reload what changed via REST */ });
connection.onreconnected(() => connection.invoke("JoinCase", caseId));
await connection.start();
await connection.invoke("JoinCase", caseId); // rejected if the user can't see the case
```

### 3.7 Dónde vive cada cosa

La cookie es SameSite=Lax, así que el frontend y la API deben estar en el **mismo sitio**:

| Frontend | API | ¿Funciona? |
|---|---|---|
| `http://localhost:3000` | `http://localhost:8000` | ✅ |
| `https://app.tu-dominio.com` | `https://api.tu-dominio.com` | ✅ |
| `https://tu-dominio.com` | `https://api.otro-dominio.com` | ❌ Habría que cambiar la cookie a SameSite=None en el backend |

El origen del frontend también debe estar en `Cors__AllowedOrigins` del backend.

---

## 4. Probar en local sin Google

Mientras no exista el cliente OAuth, activa el modo de desarrollo en tu
`appsettings.Development.json` (`"DevSignIn": { "Enabled": true }`), arranca la API con
`dotnet run --project src/API/Evidentia.Api` y entra con cualquier correo:

```bash
curl -c cookies.txt -X POST http://localhost:8000/api/auth/google \
  -H "Content-Type: application/json" -H "X-Evidentia-Client: web" \
  -d '{"credential": "dev:ana@example.com"}'

curl -b cookies.txt http://localhost:8000/api/auth/me
```

En el frontend se puede poner un campo de correo que envíe `dev:${email}` al mismo endpoint, solo
cuando `import.meta.env.DEV` sea verdadero. Para entrar con el rol `team`, usa un correo de
`Identity:TeamEmails`.

---

## 5. Problemas frecuentes

| Síntoma | Causa y solución |
|---|---|
| Google muestra `origin_mismatch` | El origen exacto (esquema, dominio y puerto) no está en *Authorized JavaScript origins*. Agrégalo y espera unos minutos. |
| `401 Identity.InvalidGoogleToken` | El `VITE_GOOGLE_CLIENT_ID` del frontend no es el mismo `Identity:Google:ClientId` del backend, o el token expiró: envíalo al backend apenas Google lo entrega, sin guardarlo. |
| `401 Identity.EmailNotVerified` | La cuenta de Google no tiene el correo verificado. |
| `500 Identity.GoogleSignInNotConfigured` | Falta `Identity:Google:ClientId` en el backend. |
| `400 Security.ClientHeaderRequired` | Falta la cabecera `X-Evidentia-Client` en un POST, PUT, PATCH o DELETE. Usa `api()`. |
| `/api/auth/me` da 401 justo después de entrar | La cookie no viaja: falta `credentials: "include"`, el frontend y la API no son del mismo sitio (3.7), o el origen no está en `Cors__AllowedOrigins`. |
| Google bloquea a alguien con "acceso denegado" | La app está en *Testing*: agrégalo como usuario de prueba o publica la app (paso 6). |
| El botón no aparece | El script de Google no cargó (bloqueador de anuncios o CSP), o es un *webview* de Android o iOS, que Google no soporta. |

## Referencias

- Obtener el ID de cliente: <https://developers.google.com/identity/gsi/web/guides/get-google-api-clientid>
- Verificar el ID token en el servidor: <https://developers.google.com/identity/gsi/web/guides/verify-google-id-token>
- Clientes OAuth (Google Auth Platform): <https://support.google.com/cloud/answer/15549257>
- Público y estado de publicación: <https://support.google.com/cloud/answer/15549945>
- Desarrollo de la marca: <https://support.google.com/cloud/answer/15549049>
- Navegadores soportados: <https://developers.google.com/identity/gsi/web/guides/supported-browsers>
- Backend: [`README.md`](../README.md) (sección Autenticación) y `.claude/rules/auth.md`.
