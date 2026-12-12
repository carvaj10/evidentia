# Reglas generales — backend de Evidentia

## Qué es

Backend de **Evidentia**, una plataforma para analizar disputas. Un **caso** reúne **evidencias**
(PDF, imágenes, exportaciones de chat). Un motor de documentos las procesa, unos agentes de IA las
analizan y el resultado es un **informe**.

Este backend orquesta el flujo y es la única puerta de entrada del frontend:

```
apps/frontend ──REST /api + SignalR /hubs/cases──► apps/backend (.NET, :8000) ──► PostgreSQL · Redis · storage
                                                          ├──HTTP──► services/document-engine (:8002)
                                                          └──HTTP──► services/ai-engine (:8001)
```

Los contratos JSON compartidos están en `packages/contracts/*.schema.json` y son la fuente de verdad.
Cambiar uno es un cambio de contrato: va en un PR propio y lo aprueba todo el equipo.

## Stack

- **.NET 10** (`net10.0`). Es un monolito modular con Clean Architecture y DDD.
- **PostgreSQL**: una sola base de datos, un schema por módulo. Nombres en snake_case.
- **Sin multitenancy**: no hay tenants, ni columna `TenantId`, ni base de datos por cliente.
- **EF Core** se usa para los comandos (repositorios y unit of work). **Dapper** se usa para las
  queries.
- **Wolverine** es el bus y el mediador. Está detrás de `ICommand`/`IQuery`/`ISender`; no se usa
  MediatR. La persistencia durable está en el schema `wolverine`.
- **Redis** sirve como caché (`ICacheService`), como backplane de SignalR y para las claves de
  Data Protection que cifran la cookie de sesión.
- **AWS**: correo con SES (`IEmailSender`), SMS con SNS (`ISmsSender`) y S3 como alternativa de
  `IFileStorage` (`Storage:Provider`).
- **SignalR** es el canal de tiempo real, con el hub `/hubs/cases`.
- **Autenticación**: inicio de sesión con Google (`Google.Apis.Auth` valida el ID token) y sesión
  por cookie httpOnly. Privado por defecto; roles `client` y `team` (ver `auth.md`).
- **FluentValidation** usa códigos genéricos (`ValidationCodes`).
- **OpenAPI con Scalar** se publica en `/docs`, salvo en producción.
- **Serilog** para logs, y health checks en `/health`.
- **Analizadores**: `AnalysisMode=All`, `TreatWarningsAsErrors` y SonarAnalyzer. **Un warning rompe
  el build.**
- **Pruebas**: xUnit, Shouldly y NSubstitute para los unitarios. Testcontainers (PostgreSQL y Redis)
  para los de integración.

## Estructura

```
apps/backend/
├── Evidentia.slnx
├── Directory.Build.props / Directory.Packages.props   # build común + versiones centralizadas (CPM)
├── src/
│   ├── API/Evidentia.Api/              # host: Program.cs, middleware, migraciones, modules.*.json
│   ├── Common/
│   │   ├── Evidentia.Common.Domain/          # Entity, Result, Error, catálogos, ValidationCodes
│   │   ├── Evidentia.Common.Application/     # ICommand/IQuery/ISender, IUnitOfWork, ICacheService,
│   │   │                                      # IFileStorage, ICaseEventPublisher, IMessageScheduler,
│   │   │                                      # IEmailSender, ISmsSender
│   │   ├── Evidentia.Common.Infrastructure/  # EF/Npgsql, Wolverine (Sender), Redis, SignalR, storage,
│   │   │                                      # AWS (SES, SNS, S3)
│   │   └── Evidentia.Common.Presentation/    # IEndpoint, ApiResults, Match
│   └── Modules/{Identity,Cases,Evidences,Analyses,Reports}/
│       └── Evidentia.Modules.{Module}.{Domain,Application,Infrastructure,Presentation,PublicApi}/
└── tests/
    ├── Evidentia.Common.UnitTests/      # unitarios de Common
    ├── Evidentia.Modules.{Module}.UnitTests/  # unitarios de cada módulo (hoy Identity y Cases)
    └── Evidentia.IntegrationTests/      # ÚNICO proyecto de integración (Testcontainers)
```

## Principios

1. **Las dependencias apuntan hacia Domain.** Domain no depende de nada. Infrastructure implementa
   las interfaces de Application.
2. **Los módulos están encapsulados.** Se comunican por integration events o por la interfaz de su
   `PublicApi`, y guardan los ids de otros módulos por valor. Nunca hay una FK entre schemas
   (ver `architecture.md`).
3. **Los fallos esperados se devuelven con `Result`.** Las excepciones quedan para lo inesperado.
4. **Los errores no llevan texto.** Llevan `Code` y `Parameters`, y el texto ES/EN vive en catálogos
   (ver `domain.md`).
5. **La API habla snake_case**, igual que los contratos (`case_id`, `created_at`, `"not_found"`). La
   conversión es automática: en C# todo sigue en PascalCase.

## Convenciones de nombres

| Artefacto | Patrón | Ejemplo |
|---|---|---|
| Command | `{Verbo}{Entidad}Command` | `CreateCaseCommand` |
| Query | `Get{X}Query` | `GetCaseQuery`, `GetCasesQuery` |
| Handler | `{Command/Query}Handler` | `CreateCaseCommandHandler` |
| Validator | `{Command}Validator` | `CreateCaseCommandValidator` |
| Response | `{X}Response` | `CaseResponse` |
| Errores | `{Entidad}Errors` + `{Entidad}ErrorCatalog` | `CaseErrors`, `CaseErrorCatalog` |
| Endpoint | `{CasoDeUso}.cs` | `Cases/CreateCase.cs` |
| Domain event | `{Entidad}{Hecho}DomainEvent` | `CaseCreatedDomainEvent` |
| Integration event | `{Entidad}{Hecho}IntegrationEvent` | `EvidenceProcessedIntegrationEvent` |

Los campos privados van en `_camelCase` y las interfaces llevan el prefijo `I`.

## Reglas de respuesta

1. Responder **siempre en español**.
2. Escribir el **código en inglés**: nombres, comentarios, strings y logs.
3. Seguir las reglas de `.claude/rules/` y las skills de `.claude/skills/`. Si el código y una
   regla no coinciden, manda el código: arregla la regla en el mismo cambio.
4. Terminar con `dotnet build Evidentia.slnx` sin warnings, y con `dotnet test` en verde para lo
   que se tocó.
5. No hacer commit ni push sin que lo pidan.

## Comandos

```bash
docker compose up -d --build                         # API + PostgreSQL + Redis (apps/backend/docker-compose.yml)
docker compose up -d postgres redis                  # solo las dependencias, para dotnet run
dotnet run --project src/API/Evidentia.Api           # http://localhost:8000/docs
dotnet build Evidentia.slnx
dotnet test Evidentia.slnx                           # la integración necesita Docker
dotnet tool restore && dotnet ef migrations add ...  # ver infrastructure.md
```

## Índice de reglas

| Archivo | Cuándo aplica |
|---|---|
| `architecture.md` | módulos, capas, dependencias y comunicación entre módulos |
| `domain.md` | entidades, errores, catálogos, domain events y enums |
| `application.md` | commands, queries, validators, handlers y trabajo en segundo plano |
| `infrastructure.md` | EF Core, migraciones, Redis, storage, Wolverine y clientes HTTP |
| `presentation.md` | endpoints, errores HTTP y subida de archivos |
| `realtime.md` | SignalR, eventos de caso y backplane Redis |
| `auth.md` | inicio de sesión con Google, cookie, roles, quién ve un caso y CSRF |
| `patterns.md` | Result, UoW por módulo, domain e integration events, y el flujo completo de un caso |
| `coding-style.md` | estilo C# (lo impone `.editorconfig` en el build) |
| `testing.md` | los dos tipos de prueba y qué va en cada uno |
