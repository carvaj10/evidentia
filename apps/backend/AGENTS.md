# AGENTS.md — backend de Evidentia

Guía para agentes de IA que trabajan en `apps/backend`. Responde en **español** y escribe el
código (nombres, comentarios, strings, logs) en **inglés**.

## Qué es

Es la API de Evidentia en .NET 10, un monolito modular con Clean Architecture y DDD. Orquesta
casos de disputa, evidencias, análisis con IA e informes. Es la única puerta del frontend: REST en
`/api` y tiempo real con SignalR en `/hubs/cases`. Por detrás llama a `services/document-engine`
(:8002) y a `services/ai-engine` (:8001).

- **Sin multitenancy**: una base PostgreSQL con un schema por módulo (`identity`, `cases`,
  `evidences`, `analyses`, `reports`).
- **Inicio de sesión con Google** (cualquier cuenta) y sesión por cookie httpOnly. Roles: `client`
  (sus casos y los que le compartieron) y `team` (además, estadísticas).
- **Redis** sirve como caché, como backplane de SignalR y para las claves de la cookie de sesión.
- **AWS**: correo con SES (`IEmailSender`), SMS con SNS (`ISmsSender`) y S3 como alternativa de
  `IFileStorage`. Se envía solo desde handlers en segundo plano.
- **Wolverine** es el bus y el mediador, detrás de `ISender` (no se usa MediatR), con colas
  durables en el schema `wolverine`.
- **La API habla snake_case**, como los contratos de `packages/contracts/`, que son la fuente de
  verdad.

## Comandos (desde `apps/backend`)

```bash
docker compose up -d --build                                       # API + PostgreSQL + Redis (docker-compose.yml de esta carpeta)
docker compose up -d postgres redis                                # solo las dependencias, para dotnet run
dotnet run --project src/API/Evidentia.Api                         # http://localhost:8000/docs
dotnet build Evidentia.slnx                                        # 0 warnings: un warning rompe el build
dotnet test Evidentia.slnx                                         # la integración necesita Docker
dotnet tool restore                                                # dotnet-ef (migraciones)
```

## Reglas

Las reglas detalladas están en `.claude/rules/`. Cada archivo declara en `paths:` a qué archivos
aplica. **Si tu herramienta no las carga sola (o abriste el monorepo desde la raíz), lee la que
corresponda antes de editar:**

| Si tocas… | Lee |
|---|---|
| cualquier cosa | `general.md` |
| proyectos, módulos, dependencias | `architecture.md` |
| `*.Domain` | `domain.md` |
| `*.Application` | `application.md` + `patterns.md` |
| `*.Infrastructure`, `Program.cs`, configuración, Dockerfile | `infrastructure.md` |
| `*.Presentation`, endpoints | `presentation.md` |
| SignalR, eventos de caso | `realtime.md` |
| sesión, roles, acceso a casos, `Identity` | `auth.md` |
| `*.cs` en general | `coding-style.md` |
| `tests/` | `testing.md` |

## Lo que no se negocia

1. Las dependencias apuntan hacia Domain. Un módulo solo ve el `PublicApi` de otro, y nunca hay
   una FK entre schemas.
2. Los handlers de Wolverine son **`public sealed`**. Si son `internal`, fallan en runtime.
3. Los commands usan el **`I{Module}UnitOfWork`** de su módulo, nunca `IUnitOfWork`. Las queries
   usan Dapper, con el schema calificado.
4. Los fallos esperados devuelven `Result`. `Error` no lleva texto: el texto ES/EN está en
   `{Entity}ErrorCatalog`, registrado en `ErrorCatalogEndpoint`.
5. Los validators usan `ValidationCodes` + `.WithState(...)`, nunca `.WithMessage`.
6. Los eventos en tiempo real se emiten con `ICaseEventPublisher` **después del commit**, y su tipo
   sale de `CaseEventTypes` (que es contrato).
7. Las llamadas a los motores se hacen en segundo plano (`IMessageScheduler`), nunca dentro del
   request.
8. Hay dos tipos de prueba: unitarias con mocks y de integración con Testcontainers (un solo
   proyecto). Nunca SQLite ni InMemory.
9. Cambiar `packages/contracts/` va en su propio PR, aprobado por todo el equipo.
10. Ningún secreto va en el repositorio. No se hace commit ni push sin que lo pidan.
12. **Solo se modifica `apps/backend`.** Lo que el backend necesite fuera de esta carpeta (compose,
    CI, `Makefile`, `.env.example`, la documentación de la raíz, los contratos) no se toca: se
    deja propuesto en `docs/cambios-fuera-del-backend/` (explicación y parche) para su dueño.
11. Todo es **privado por defecto** (FallbackPolicy). El usuario sale de `ICurrentUser`, nunca del
    request. Un caso solo lo ven su dueño y sus invitados, y uno ajeno responde 404.

## Pendiente (decisiones abiertas)

- **Quitar acceso**: hoy no se puede retirar una invitación ni transferir un caso.

<!-- vasto:skills inicio -->
## Skills de IA

Antes de una tarea, lee la skill que corresponda:

- **add-feature**: Crea un caso de uso completo (command o query, handler, validator, endpoint y pruebas) en un módulo. Ruta: `.claude/skills/add-feature/SKILL.md`
- **add-entity**: Agrega una entidad de dominio de punta a punta (errores y catálogo, EF, enums nativos, migración). Ruta: `.claude/skills/add-entity/SKILL.md`
- **add-tests**: Pruebas unitarias con mocks (handlers, validators, dominio), sin base de datos. Ruta: `.claude/skills/add-tests/SKILL.md`
- **add-integration-tests**: Pruebas contra la API real con PostgreSQL y Redis en Testcontainers, incluido SignalR. Ruta: `.claude/skills/add-integration-tests/SKILL.md`
- **add-realtime-event**: Emite un evento de caso al frontend por SignalR después del commit. Ruta: `.claude/skills/add-realtime-event/SKILL.md`
- **ca-review**: Revisa los cambios contra las convenciones del backend. Ruta: `.claude/skills/ca-review/SKILL.md`
- **commits-convencionales**: Escribe mensajes de commit con el formato «tipo(ámbito): descripción» en español. Úsala siempre que vayas a crear un commit. Ruta: `.claude/skills/commits-convencionales/SKILL.md`
- **depurar**: Método para depurar fallos en cuatro pasos (reproducir, aislar, arreglar y verificar). Ruta: `.claude/skills/depurar/SKILL.md`
- **documentar**: Mantiene un README y un CHANGELOG breves y al día. Ruta: `.claude/skills/documentar/SKILL.md`
- **pruebas**: Escribe y ejecuta las pruebas detectando la herramienta del proyecto. Ruta: `.claude/skills/pruebas/SKILL.md`
- **revisar-cambios**: Revisa el diff antes de hacer commit (errores, restos de depuración, secretos y pruebas). Ruta: `.claude/skills/revisar-cambios/SKILL.md`
- **seguridad-basica**: Comprobaciones básicas de seguridad (secretos, validación de entradas y dependencias). Ruta: `.claude/skills/seguridad-basica/SKILL.md`
<!-- vasto:skills fin -->
