# AI Engine · `services/ai-engine`

| Responsable | Rama | Puerto |
| ----------- | ---- | ------ |
| **José** (IA) | `feature/ai-engine` | 8001 |

Servicio **sin estado** con los 6 agentes de Evidentia. Recibe un caso y sus evidencias (texto por página) y devuelve análisis que cumplen [`analysis.schema.json`](../../packages/contracts/analysis.schema.json). No accede a la base de datos: solo lo llama el backend.

## Endpoints

| Método | Ruta | Entrada | Salida |
| ------ | ---- | ------- | ------ |
| GET | `/health` | — | `{status}` |
| POST | `/agents/{agent}/run` | `AnalysisRequest` ([`analysis-request.schema.json`](../../packages/contracts/analysis-request.schema.json)) | `Analysis` |
| POST | `/workflows/case-analysis` | `AnalysisRequest` con `scope: "case"` | `Analysis[]`, uno por agente |

El backend usa los dos:

1. **Por documento:** `POST /agents/investigator/run` con `scope: "document"` y una sola evidencia.
2. **Por caso:** `POST /workflows/case-analysis` con todas las evidencias procesadas.

### Errores

El backend decide si reintenta solo por el código HTTP:

| Código | Cuándo | ¿El backend reintenta? |
| ------ | ------ | --------------------- |
| 422 | Petición inválida, agente desconocido, `scope` incorrecto, o Claude rechaza la petición o el contenido | No |
| 413 | El caso y sus evidencias no caben en una petición (`MAX_INPUT_CHARS`) | No |
| 502 | Claude devolvió una respuesta que no se puede usar (por ejemplo, cortada) | Sí, una vez |
| 503 | Claude no responde, o faltan las credenciales | Sí, una vez |

El cuerpo del error es `{ "code": "...", "detail": "..." }`.

## Cómo funciona

```
investigator ─┬─ verifier ────┬─ negotiator ─┬─ reporter
              └─ contractual ─┘              └─ auditor
```

- **Flujo (`app/workflows/case_analysis.py`):** un grafo de LangGraph. Los agentes de una misma columna corren en paralelo, así que son 4 llamadas seguidas en vez de 6 y el caso completo cabe en los 600 s que espera el backend.
- **Contexto compartido (`app/memory/`):** el caso y el texto de cada página van una sola vez en el prompt de sistema, con `evidence_id` y número de página explícitos. Es igual para los 6 agentes, así que Claude lo **cachea**.
- **Cada agente** lee lo que concluyeron los anteriores (`reads` en `app/agents/<agente>/__init__.py`).
- **Salida estructurada:** Claude responde con el esquema `AgentOutput` (`app/schemas/contracts.py`), validado con Pydantic. El motor le añade `id`, `case_id`, `scope`, `evidence_id`, `agent` y `created_at`.
- **Citas:** cada hallazgo, contradicción y evento cita el fragmento literal de la página (`app/prompts/base.md`). El backend descarta las citas que no aparecen en el texto.
- **Fallbacks:** si Claude rechaza una petición por seguridad, la API la reintenta sola con otro modelo (`fallbacks: "default"`, beta `server-side-fallback-2026-07-01`).

## Carpetas

| Carpeta | Contenido |
| ------- | --------- |
| `app/agents/<agente>/` | Definición de cada agente: qué agentes anteriores lee |
| `app/prompts/` | `base.md` (reglas comunes y de citas) y un `.md` por agente. **Aquí se ajusta el comportamiento** |
| `app/orchestrator/` | Ejecuta un agente y envuelve su salida en el contrato `Analysis` |
| `app/workflows/` | El grafo del análisis del caso |
| `app/providers/` | Cliente de Claude: salida estructurada y traducción de errores a HTTP |
| `app/memory/` | Contexto del caso y salidas de los agentes anteriores |
| `app/schemas/` | Modelos Pydantic de los contratos |
| `app/config/` | Variables de entorno |
| `app/tools/` | Vacía: para herramientas que los agentes usen más adelante |

## Configuración

Variables del `.env` de la raíz:

| Variable | Por defecto | Qué hace |
| -------- | ----------- | -------- |
| `ANTHROPIC_API_KEY` | — | Clave de Claude. En local también vale `ant auth login` |
| `LLM_MODEL` | `claude-opus-5-5` | Modelo |
| `LLM_EFFORT` | `medium` | `low` … `max`: más alto, más minucioso y más lento |
| `LLM_MAX_TOKENS` | `16000` | Máximo de tokens de salida por agente |
| `LLM_TIMEOUT_SECONDS` | `240` | Tiempo máximo por llamada a Claude |
| `MAX_INPUT_CHARS` | `2400000` | Por encima de este tamaño, la petición se rechaza con 413 |

## Desarrollo local sin Docker

```bash
cd services/ai-engine
python -m venv .venv && source .venv/bin/activate
pip install -r requirements.txt
export ANTHROPIC_API_KEY=...        # o: ant auth login
uvicorn app.main:app --reload --port 8001   # http://localhost:8001/docs
pytest                              # usan un modelo simulado: no llaman a Claude
```

## Pendiente

- [ ] Probar con casos reales de `examples/demo-cases/` y ajustar los prompts.
- [ ] Medir el tiempo del flujo completo con documentos largos y elegir `LLM_EFFORT`.
- [ ] Herramientas en `app/tools/` si algún agente las necesita (por ejemplo, cálculo de plazos legales).
