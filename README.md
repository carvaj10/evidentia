# Evidentia

Plataforma que analiza las evidencias de una disputa (contratos, recibos, conversaciones de WhatsApp, fotos…) con un equipo de agentes de IA: reconstruye la cronología, detecta contradicciones, revisa cláusulas, propone una negociación y genera un informe final.

> **Estado:** esqueleto. Cada módulo arranca y responde en `/health`, pero todavía no hay lógica de negocio.

---

## Índice

1. [Arranque rápido](#1-arranque-rápido)
2. [Arquitectura](#2-arquitectura)
3. [Estructura del repositorio](#3-estructura-del-repositorio)
4. [Equipo y responsabilidades](#4-equipo-y-responsabilidades)
5. [Contratos entre módulos](#5-contratos-entre-módulos)
6. [Plan de trabajo por fases](#6-plan-de-trabajo-por-fases)
7. [Flujo de Git](#7-flujo-de-git)
8. [Reglas del equipo](#8-reglas-del-equipo)

---

## 1. Arranque rápido

Requisitos: Docker y Docker Compose.

```bash
cp .env.example .env        # o: make setup
docker compose up -d --build   # o: make up
```

| Servicio        | URL                          |
| --------------- | ---------------------------- |
| Frontend        | http://localhost:3000        |
| Backend         | http://localhost:8000/docs (Scalar) |
| AI Engine       | http://localhost:8001/docs   |
| Document Engine | http://localhost:8002/docs   |
| PostgreSQL      | `localhost:5432`             |
| Redis           | `localhost:6379`             |

Otros comandos: `make logs`, `make logs s=backend`, `make ps`, `make test`, `make down`.

El código de los módulos Python y del frontend se monta como volumen, así que los cambios se recargan solos. El backend (.NET) se reconstruye con `docker compose up -d --build backend`, o se ejecuta en local con `dotnet watch` (ver [`apps/backend/README.md`](apps/backend/README.md)).

---

## 2. Arquitectura

```
                  ┌──────────────────────────┐
                  │  Frontend  (React · 3000) │
                  └────────────┬─────────────┘
                     REST + SignalR
                  ┌────────────▼─────────────┐
                  │  Backend  (.NET 10 · 8000)│──────► PostgreSQL
                  └──────┬─────────────┬─────┘──────► Redis (caché + backplane SignalR)
                         │             │      ──────► File storage (local)
                    REST │             │ REST
       ┌─────────────────▼───┐   ┌─────▼──────────────────┐
       │ AI Engine (8001)    │   │ Document Engine (8002) │
       │ investigación,      │   │ extracción PDF, OCR,   │
       │ contradicciones,    │   │ conversaciones,        │
       │ negociación,        │   │ normalización          │
       │ informes            │   │                        │
       └─────────────────────┘   └────────────────────────┘
```

**Regla clave:** el frontend **solo** habla con el backend. El backend es el único que llama al AI Engine y al Document Engine, y el único que escribe en la base de datos. Los dos motores no guardan estado: reciben datos y devuelven JSON.

### Stack

| Módulo          | Tecnologías                         |
| --------------- | ----------------------------------- |
| Frontend        | React, TypeScript, Vite, Tailwind, shadcn/ui |
| Backend         | .NET 10, ASP.NET Core Minimal APIs, EF Core + Dapper, Wolverine, SignalR |
| AI Engine       | Python, FastAPI, LangGraph, Pydantic |
| Document Engine | Python, FastAPI, PyMuPDF, Tesseract, Pillow |
| Base de datos   | PostgreSQL 16                       |
| Caché           | Redis 7 (también backplane de SignalR) |
| Comunicación    | REST y SignalR (WebSockets)         |
| Infraestructura | Docker Compose                      |

---

## 3. Estructura del repositorio

```
evidentia/
├── apps/
│   ├── frontend/            # Persona 4 — interfaz web
│   └── backend/             # Persona 3 — API principal, BD, archivos
├── services/
│   ├── ai-engine/           # Persona 1 (José) — agentes de IA
│   └── document-engine/     # Persona 2 — extracción y OCR
├── packages/contracts/      # Esquemas JSON compartidos (¡de todos!)
├── infrastructure/
│   ├── postgres/            # Script de inicialización de la BD
│   └── storage/             # Archivos subidos (no se versionan)
├── examples/                # Datos de prueba para la demo
├── docs/                    # Arquitectura, API, agentes, setup
├── .github/                 # CI y CODEOWNERS
├── docker-compose.yml
├── .env.example
└── Makefile
```

Cada módulo tiene su propio `README.md` con el detalle de carpetas y la lista de tareas.

---

## 4. Equipo y responsabilidades

| Persona | Rol | Carpeta | Rama | Puerto |
| ------- | --- | ------- | ---- | ------ |
| **José** | IA | [`services/ai-engine`](services/ai-engine/README.md) | `feature/ai-engine` | 8001 |
| **Persona 2** | Documentos | [`services/document-engine`](services/document-engine/README.md) | `feature/document-engine` | 8002 |
| **Persona 3** | Backend | [`apps/backend`](apps/backend/README.md) | `feature/backend` | 8000 |
| **Persona 4** | Frontend | [`apps/frontend`](apps/frontend/README.md) | `feature/frontend` | 3000 |

### 🧠 José — AI Engine

Es dueño de **todo lo que razona** sobre las evidencias.

- Los 6 agentes: `investigator`, `verifier`, `contractual`, `negotiator`, `reporter`, `auditor`.
- El orquestador y los flujos con LangGraph (qué agente se ejecuta, en qué orden).
- Los prompts, la conexión con el proveedor del LLM y la memoria del caso.
- Que toda respuesta cumpla `analysis.schema.json`.
- **Entrega:** los endpoints `POST /agents/{agent}/run` y `POST /workflows/case-analysis`.

### 📄 Persona 2 — Document Engine

Es dueña de **convertir archivos en datos**.

- Extractores para PDF, imágenes, chats de WhatsApp, documentos y recibos.
- OCR con Tesseract (español) para imágenes y PDF escaneados.
- Normalizar fechas, importes y nombres; extraer metadatos y calcular el hash SHA-256.
- Que toda salida cumpla `evidence.schema.json`.
- Preparar los archivos de ejemplo de `examples/`.
- **Entrega:** el endpoint `POST /extract`.

### ⚙️ Persona 3 — Backend

Es dueño de **la API, los datos y la coordinación**.

- Modelos y migraciones de PostgreSQL (casos, evidencias, análisis).
- Subida y almacenamiento de archivos en `infrastructure/storage`.
- Llamar al Document Engine y al AI Engine (`app/integrations/`).
- Emitir eventos en tiempo real por SignalR (`event.schema.json`), con Redis como backplane.
- Inicio de sesión con Google, roles (cliente / equipo) y quién ve cada caso.
- Generar y servir el informe final (PDF) a partir de lo que devuelve el `reporter`.
- Mantener `docker-compose.yml` y la CI funcionando.
- **Entrega:** la API REST `/api/...` y el hub SignalR `/hubs/cases`.

### 🎨 Persona 4 — Frontend

Es dueño de **lo que ve el usuario** y de la demo.

- Configurar shadcn/ui y la navegación.
- Pantallas: lista de casos, detalle del caso, subida de evidencias, cronología, panel de agentes, negociación e informes.
- Cliente de la API (`src/services/`) y conexión al hub SignalR (`@microsoft/signalr`) para el progreso en vivo.
- Tipos TypeScript generados a partir de `packages/contracts/`.
- **Entrega:** el flujo de la demo de principio a fin en el navegador.

### Responsabilidades compartidas

| Tarea | Responsable principal | Revisan |
| ----- | --------------------- | ------- |
| Contratos JSON (`packages/contracts/`) | Todos (los acuerdan juntos en la Fase 0) | Todos |
| `docker-compose.yml`, `Makefile`, CI | Persona 3 | José |
| Casos de demo (`examples/demo-cases/`) | Persona 2 | José |
| Documentación (`docs/`) | Cada uno documenta su módulo | — |
| Presentación final de la demo | Persona 4 | Todos |

---

## 5. Contratos entre módulos

Los esquemas viven en [`packages/contracts/`](packages/contracts) y son **la única fuente de verdad** sobre la forma de los datos:

| Archivo | Qué describe | Lo produce | Lo consume |
| ------- | ------------ | ---------- | ---------- |
| `case.schema.json` | Un caso y sus partes | Backend | Frontend, AI Engine |
| `evidence.schema.json` | Una evidencia ya procesada | Document Engine | Backend, AI Engine, Frontend |
| `analysis.schema.json` | El resultado de un agente | AI Engine | Backend, Frontend |
| `event.schema.json` | Eventos en tiempo real (SignalR) | Backend | Frontend |

### Endpoints entre servicios

| Servicio | Endpoint | Entrada | Salida |
| -------- | -------- | ------- | ------ |
| Document Engine | `POST /extract` | archivo (multipart) + `case_id` + `type` | `Evidence` |
| AI Engine | `POST /agents/{agent}/run` | `{ case, evidences[] }` | `Analysis` |
| AI Engine | `POST /workflows/case-analysis` | `{ case, evidences[] }` | `Analysis[]` |
| Backend | `POST /api/auth/google` | `{ credential }` (ID token de Google) | usuario + cookie de sesión |
| Backend | `GET /api/auth/me` | — | usuario actual y rol (`client`/`team`) |
| Backend | `GET/POST /api/cases` | — / `Case` | `Case[]` / `Case` (solo los propios y los compartidos) |
| Backend | `GET /api/cases/{id}` | — | `Case` |
| Backend | `POST /api/cases/{id}/evidences` | archivo (multipart) | `Evidence` |
| Backend | `POST /api/cases/{id}/analyze` | — | `202 Accepted` (progreso por SignalR) |
| Backend | `GET /api/cases/{id}/analyses` | — | `Analysis[]` |
| Backend | `GET /api/cases/{id}/report` | — | PDF |
| Backend | `POST /api/cases/{id}/members` | `{ email }` | `204` (invita a ver el caso; solo el dueño) |
| Backend | `GET /api/statistics/cases` · `/users` | — | estadísticas (solo equipo Evidentia) |
| Backend | SignalR `/hubs/cases` | `JoinCase(caseId)` | flujo de `Event` (`ReceiveCaseEvent`) |

Más detalle en [`docs/api.md`](docs/api.md). Inicio de sesión con Google: [`apps/backend/docs/auth-google.md`](apps/backend/docs/auth-google.md).

> **Cambiar un contrato** requiere un PR propio que toque solo `packages/contracts/` y la aprobación de las 4 personas. Así nadie rompe a los demás sin avisar.

---

## 6. Plan de trabajo por fases

Pensado para que nadie se quede bloqueado esperando a otro: cada uno trabaja con **datos simulados (mocks)** que cumplen los contratos hasta que el módulo real esté listo.

### Fase 0 — Acuerdos (todos juntos, ~1 h)

- [ ] Revisar y cerrar los 4 esquemas de `packages/contracts/`.
- [ ] Confirmar los endpoints de la tabla anterior.
- [ ] Cada uno crea su rama `feature/...` desde `develop`.
- [ ] Todos consiguen levantar `docker compose up` en su máquina.

### Fase 1 — Desarrollo en paralelo con mocks

| José (IA) | Persona 2 (Documentos) | Persona 3 (Backend) | Persona 4 (Frontend) |
| --------- | ---------------------- | ------------------- | -------------------- |
| `POST /agents/{agent}/run` devolviendo un `Analysis` fijo | `POST /extract` devolviendo un `Evidence` fijo | Modelos + migraciones + CRUD de casos | Layout, navegación y shadcn/ui |
| Proveedor de LLM + primer prompt (`investigator`) | Extractor de PDF (PyMuPDF) | Subida de archivos a storage | Lista y detalle de casos (con datos mock) |
| Grafo de LangGraph con 2 agentes | OCR de imágenes (Tesseract) | Clientes HTTP a los dos motores | Pantalla de subida de evidencias |
| Esquemas Pydantic = `analysis.schema.json` | Parser de exportación de WhatsApp | Hub SignalR con eventos de prueba | Cronología y panel de agentes |

### Fase 2 — Integración

- [ ] **Backend ↔ Document Engine:** subir un PDF real y guardar la `Evidence` resultante.
- [ ] **Backend ↔ AI Engine:** lanzar `case-analysis` y guardar los `Analysis`.
- [ ] **Backend ↔ Frontend:** sustituir los mocks por la API real y el hub SignalR.
- [ ] Completar los 6 agentes y el flujo completo de negociación + informe.

### Fase 3 — Demo

- [ ] 2–3 casos completos en `examples/demo-cases/`.
- [ ] Informe PDF descargable.
- [ ] Ensayo de la demo de principio a fin y PR final `develop → main`.

---

## 7. Flujo de Git

```
main                         ← solo versiones estables (demo)
└── develop                  ← integración
    ├── feature/ai-engine        (José)
    ├── feature/document-engine  (Persona 2)
    ├── feature/backend          (Persona 3)
    └── feature/frontend         (Persona 4)
```

1. Todos parten de `develop` y abren sus PR **hacia `develop`**.
2. Haz `git pull origin develop` en tu rama a menudo para no acumular conflictos.
3. La CI ([`.github/workflows/ci.yml`](.github/workflows/ci.yml)) ejecuta los tests y el build del frontend en cada PR.
4. `CODEOWNERS` pide revisión automática al dueño de cada carpeta (edita los usuarios reales en [`.github/CODEOWNERS`](.github/CODEOWNERS)).
5. Solo se fusiona `develop → main` cuando todo funciona junto.

Mensajes de commit sugeridos: `feat(ai-engine): ...`, `fix(backend): ...`, `docs: ...`.

---

## 8. Reglas del equipo

- **Cada uno toca solo su carpeta.** Si necesitas algo de otro módulo, pídelo (issue o mensaje) en vez de editarlo.
- **Los contratos mandan.** Si tu salida no cumple el esquema, es un bug.
- **Nada de secretos en Git.** Las claves van en `.env` (ignorado); `.env.example` solo lleva nombres de variables.
- **Cada endpoint nuevo, con su test.** Aunque sea uno mínimo como `tests/test_health.py`.
- **Documenta tu módulo** en su `README.md` y en `docs/`.
