# AI Engine · `services/ai-engine`

| Responsable | Rama | Puerto |
| ----------- | ---- | ------ |
| **José** (IA) | `feature/ai-engine` | 8001 |

Servicio **sin estado** que recibe un caso y sus evidencias y devuelve análisis que cumplen [`analysis.schema.json`](../../packages/contracts/analysis.schema.json). No accede a la base de datos: todo llega del backend.

## Endpoints

| Método | Ruta | Entrada | Salida |
| ------ | ---- | ------- | ------ |
| GET | `/health` | — | `{status}` ✅ hecho |
| POST | `/agents/{agent}/run` | `{ case, evidences[] }` | `Analysis` |
| POST | `/workflows/case-analysis` | `{ case, evidences[] }` | `Analysis[]` |

## Carpetas

| Carpeta | Contenido |
| ------- | --------- |
| `app/agents/investigator/` | Reconstruye los hechos y la cronología |
| `app/agents/verifier/` | Detecta contradicciones entre evidencias |
| `app/agents/contractual/` | Revisa cláusulas e incumplimientos de contratos |
| `app/agents/negotiator/` | Propone acuerdos y contraofertas |
| `app/agents/reporter/` | Redacta el informe final |
| `app/agents/auditor/` | Revisa a los demás agentes: citas a evidencias, alucinaciones |
| `app/orchestrator/` | Decide qué agentes se ejecutan y en qué orden |
| `app/workflows/` | Grafos de LangGraph (p. ej. `case_analysis`) |
| `app/prompts/` | Plantillas de prompts, una por agente |
| `app/providers/` | Cliente del LLM (clave y modelo desde `.env`) |
| `app/memory/` | Estado compartido del caso durante un flujo |
| `app/tools/` | Herramientas que usan los agentes (buscar en evidencias, calcular fechas…) |
| `app/schemas/` | Modelos Pydantic, copia fiel de los contratos |
| `app/config/` | Lectura de variables de entorno |

## Tareas

- [ ] Modelos Pydantic de `Case`, `Evidence` y `Analysis` en `app/schemas/`.
- [ ] `POST /agents/{agent}/run` devolviendo un `Analysis` simulado (para desbloquear al backend).
- [ ] Proveedor del LLM en `app/providers/`.
- [ ] Agente `investigator` + su prompt.
- [ ] Agente `verifier` (contradicciones).
- [ ] Grafo `case_analysis` en LangGraph: investigator → verifier → contractual → auditor.
- [ ] Agentes `contractual`, `negotiator`, `reporter` y `auditor`.
- [ ] Toda conclusión cita sus `evidence_ids`.
- [ ] Tests con respuestas del LLM simuladas.
- [ ] Documentar los agentes en [`docs/agents.md`](../../docs/agents.md).

## Desarrollo local sin Docker

```bash
cd services/ai-engine
python -m venv .venv && source .venv/bin/activate
pip install -r requirements.txt
uvicorn app.main:app --reload --port 8001
pytest
```
