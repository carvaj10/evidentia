# Backend · `apps/backend`

| Responsable | Rama | Puerto |
| ----------- | ---- | ------ |
| **Persona 3** (Backend) | `feature/backend` | 8000 |

API principal. Es el **único** módulo que habla con el frontend, escribe en PostgreSQL, guarda archivos y llama a los motores de IA y documentos.

## Endpoints

| Método | Ruta | Descripción |
| ------ | ---- | ----------- |
| GET | `/health` | ✅ hecho |
| GET / POST | `/api/cases` | Listar / crear casos |
| GET | `/api/cases/{id}` | Detalle de un caso |
| POST | `/api/cases/{id}/evidences` | Subir archivo → storage → Document Engine → guardar `Evidence` |
| POST | `/api/cases/{id}/analyze` | Lanza el análisis en segundo plano (`202`) |
| GET | `/api/cases/{id}/analyses` | Resultados de los agentes |
| GET | `/api/cases/{id}/report` | Informe final en PDF |
| WS | `/ws/cases/{id}` | Eventos en vivo (`event.schema.json`) |

## Carpetas

| Carpeta | Contenido |
| ------- | --------- |
| `app/api/` | Routers de FastAPI (`cases`, `evidences`, `analyses`, `reports`) |
| `app/core/` | Configuración (`config.py` ✅), conexión a BD, CORS |
| `app/models/` | Modelos SQLAlchemy |
| `app/schemas/` | Modelos Pydantic de entrada/salida, fieles a los contratos |
| `app/repositories/` | Acceso a datos (consultas a la BD) |
| `app/services/` | Lógica de negocio (subir evidencia, lanzar análisis…) |
| `app/integrations/` | Clientes HTTP del AI Engine y del Document Engine |
| `app/storage/` | Guardar y leer archivos en `STORAGE_PATH` |
| `app/reports/` | Generación del PDF del informe |
| `app/websocket/` | Gestor de conexiones y envío de eventos |
| `migrations/` | Migraciones de Alembic |

## Tareas

- [ ] Conexión a PostgreSQL + Alembic.
- [ ] Modelos y migración inicial: `cases`, `evidences`, `analyses`.
- [ ] CRUD de casos.
- [ ] Subida de evidencias a storage.
- [ ] Clientes de `integrations/` (primero contra los mocks de los motores).
- [ ] WebSocket `/ws/cases/{id}` emitiendo eventos.
- [ ] `POST /analyze` en segundo plano, guardando cada `Analysis` y avisando por WebSocket.
- [ ] Informe PDF.
- [ ] CORS para `http://localhost:3000`.
- [ ] Tests de los endpoints.
- [ ] Mantener `docker-compose.yml`, `Makefile` y la CI.
- [ ] Documentar la API en [`docs/api.md`](../../docs/api.md).

## Desarrollo local sin Docker

```bash
cd apps/backend
python -m venv .venv && source .venv/bin/activate
pip install -r requirements.txt
uvicorn app.main:app --reload --port 8000
pytest
```
