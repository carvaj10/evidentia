---
paths:
  - "src/Modules/Identity/**"
  - "src/API/Evidentia.Api/Extensions/AuthenticationExtensions.cs"
  - "src/API/Evidentia.Api/Middleware/ClientHeaderMiddleware.cs"
  - "src/Common/**/Authentication/**"
  - "src/Common/**/Authorization/**"
  - "src/**/*.Presentation/**/*.cs"
  - "src/**/Realtime/**"
---

# Autenticación y autorización

## Cómo funciona

```
Frontend ──(botón "Sign in with Google")──► Google ──credential (ID token)──► Frontend
Frontend ──POST /api/auth/google { credential }──► API: valida el token, crea o actualiza el
                                                     usuario y responde con la cookie de sesión
Frontend ──fetch(..., credentials: "include") + X-Evidentia-Client──► API (y el hub /hubs/cases)
```

- **Cualquier cuenta de Google** puede entrar (también Gmail personal), siempre que el correo esté
  verificado. El primer inicio de sesión crea el usuario (`identity.users`).
- El usuario se identifica por el `sub` de Google (`GoogleSubject`), **nunca por el correo**.
- La sesión es una **cookie httpOnly** (`evidentia_session`): SameSite=Lax, Secure en Production, 8
  horas deslizantes. Las claves que la cifran viven en Redis (Data Protection), así que sobreviven
  a reinicios y sirven a varias instancias.
- El backend **no guarda** el ID token de Google ni pide el secreto del cliente: solo valida firma,
  `aud` (= `Identity:Google:ClientId`), emisor y expiración con `Google.Apis.Auth`.

## Roles

| Rol | Quién | Qué puede |
|---|---|---|
| `client` | cualquiera que inicia sesión | crear casos, ver los suyos y los que le compartieron, invitar a sus casos |
| `team` | correos de `Identity:TeamEmails` | lo mismo que `client` **más** las estadísticas (`/api/statistics/*`) |

- El rol **no va en la cookie**: `TeamRoleClaimsTransformation` lo calcula en cada petición desde
  `Identity:TeamEmails`. Quitar a alguien del equipo aplica de inmediato.
- El equipo ve **agregados**, no el contenido de los casos de otros.
- La columna `users.role` es solo un registro del último inicio de sesión, para estadísticas.
  ❌ No autorices leyendo esa columna.

## Quién ve un caso

Su dueño (`cases.owner_id`) y las personas que **el dueño** invitó por correo
(`cases.case_members.email`). La invitación sirve aunque la persona nunca haya entrado: verá el
caso cuando inicie sesión con ese correo de Google.

- La regla existe en dos lugares que deben coincidir:
  - `Case.CanBeSeenBy` (dominio, para los commands);
  - `CaseAccessSql.VisibleToUser` (SQL, para las queries y `ICaseAccessChecker`).
- Un caso que el usuario no puede ver responde **404 `Cases.NotFound`**, igual que uno que no
  existe. ❌ Nunca 403, porque revelaría que existe.
- Solo el dueño invita y edita el caso. Un invitado que lo intenta recibe 403
  (`Cases.OnlyOwnerCanInvite`, `Cases.OnlyOwnerCanEdit`), porque ese caso sí lo puede ver.
- Dueño e invitados suben evidencias y piden el análisis. Una evidencia la borran quien la subió y
  el dueño del caso; otro invitado recibe 403 `Evidences.CannotDelete`. Desde otro módulo, el dueño
  sale de `ICasesApi.GetAsync(...).OwnerId`.
- Todo lo que cuelgue de un caso (evidencias, análisis, informes, el hub) comprueba el acceso con
  **`ICaseAccessChecker`** (Common.Application, implementado por Cases). ❌ No consultes
  `cases.*` desde otro módulo.

## En el código

### Endpoints

- **Privado por defecto**: la `FallbackPolicy` exige sesión en todo endpoint que no diga otra cosa.
  ❌ No agregues `.RequireAuthorization()` "por si acaso": ya está.
- Solo lo público lleva `.AllowAnonymous()` con un comentario de por qué: `/health`,
  `/api/error-catalog`, `/docs`, `/openapi`, `POST /api/auth/google` y `POST /api/auth/logout`.
- Lo del equipo lleva `.RequireAuthorization(AuthorizationPolicies.Team)` y documenta
  `.ProducesProblem(StatusCodes.Status403Forbidden)`.
- Todo endpoint privado documenta `.ProducesProblem(StatusCodes.Status401Unauthorized)`.

### Handlers

- El usuario sale de **`ICurrentUser`** (`UserId`, `Email`, `IsTeamMember`).
  ❌ Nunca recibas `userId` u `ownerId` en el command o en el body: un cliente podría actuar en
  nombre de otro.
- Compara correos siempre normalizados con `EmailAddress.Normalize` (trim y minúsculas).
- Fuera de una petición HTTP (mensajes en segundo plano) no hay usuario: `ICurrentUser.UserId`
  lanza `InvalidOperationException`. Un mensaje en segundo plano lleva el id que necesite en el
  propio mensaje, puesto por el handler HTTP que lo encoló.

### Errores

- 401 y 403 salen del pipeline con Problem Details y `errors[]`: `Security.Unauthenticated` y
  `Security.Forbidden` (`SecurityErrors`, en `CommonErrorCatalog`).
- Los errores del inicio de sesión están en `UserErrorCatalog` (`Identity.*`).

## CSRF

Toda petición que cambia algo (POST, PUT, PATCH, DELETE) a `/api` o `/hubs` debe llevar la cabecera
**`X-Evidentia-Client`** (con cualquier valor). Si falta, responde 400
`Security.ClientHeaderRequired` (`ClientHeaderMiddleware`).

Un formulario o un script de otro sitio no puede enviar una cabecera propia sin preflight de CORS,
y el preflight solo pasa para `Cors:AllowedOrigins`. Junto con SameSite=Lax, esto cierra el CSRF.

## SignalR

- El hub exige sesión (la cookie viaja sola en el negotiate y en la conexión).
- `JoinCase` comprueba `ICaseAccessChecker`. Si el usuario no ve el caso, lanza
  `HubException("Cases.NotFound")`.
- El cliente agrega `X-Evidentia-Client` en `withUrl(..., { headers })`, porque el negotiate es
  un POST.

## Configuración (`modules.identity.json`, variables `Identity__...`)

| Clave | Qué es |
|---|---|
| `Identity:Google:ClientId` | ID de cliente OAuth (tipo "Aplicación web"). Público. |
| `Identity:TeamEmails` | Lista de correos del equipo. Cada entrada admite varios separados por comas. |
| `Identity:DevSignIn:Enabled` | Acepta `dev:{correo}` como credencial, sin Google. **La API no arranca si está activo en Production.** |

La guía para crear el cliente en Google Cloud y conectar el frontend está en
`apps/backend/docs/auth-google.md`.

## Pruebas

- **Unitarias**: mockea `ICurrentUser` (ver `CurrentUserStub` en `Evidentia.Modules.Cases.UnitTests`).
- **Integración**: `SignInAsync()` inicia sesión por el endpoint real con `dev:{correo}` y devuelve
  un `TestSession`, cuyo `Client` ya lleva la cookie y la cabecera. `SendAsync(command, session)` y
  `QueryAsync(query, session)` ejecutan como ese usuario. `EvidentiaApiFactory.TeamEmail` entra con
  el rol `team`.
- Cada endpoint nuevo prueba al menos: sin sesión → 401; sin acceso → 404 (o 403 si es por rol); y
  el caso feliz.
