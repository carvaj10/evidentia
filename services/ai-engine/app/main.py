"""AI Engine: Evidentia's agents. Stateless; only the backend calls it (see README)."""
import logging

from fastapi import Depends, FastAPI, Request
from fastapi.responses import JSONResponse

from app.agents import AGENTS
from app.config.settings import get_settings
from app.errors import EngineError, rejected
from app.memory.case_context import render_context
from app.orchestrator.runner import LanguageModel, run_agent, system_prompt, to_analysis
from app.providers.claude import ClaudeProvider
from app.schemas.contracts import AgentName, Analysis, AnalysisRequest
from app.workflows.case_analysis import run_case_analysis

logging.basicConfig(level=logging.INFO)

app = FastAPI(title="Evidentia ai-engine", version="0.2.0")


def get_llm() -> LanguageModel:
    if not hasattr(app.state, "llm"):
        app.state.llm = ClaudeProvider(get_settings())
    return app.state.llm


@app.exception_handler(EngineError)
async def engine_error_handler(_: Request, error: EngineError) -> JSONResponse:
    return JSONResponse(status_code=error.status_code, content={"code": error.code, "detail": error.message})


@app.get("/health")
def health() -> dict:
    return {"status": "ok", "service": "ai-engine"}


@app.post("/agents/{agent}/run", response_model=Analysis)
async def run_single_agent(
    agent: AgentName,
    request: AnalysisRequest,
    llm: LanguageModel = Depends(get_llm),
) -> Analysis:
    if request.scope == "document" and len(request.evidences) != 1:
        raise rejected("invalid_scope", "A document analysis takes exactly one evidence")

    spec = AGENTS[agent]
    system = system_prompt(render_context(request, get_settings()))
    output = await run_agent(spec, request, system, llm)

    return to_analysis(spec, request, output)


@app.post("/workflows/case-analysis", response_model=list[Analysis])
async def case_analysis(request: AnalysisRequest, llm: LanguageModel = Depends(get_llm)) -> list[Analysis]:
    if request.scope != "case":
        raise rejected("invalid_scope", "The case workflow takes scope 'case'")

    system = system_prompt(render_context(request, get_settings()))

    return await run_case_analysis(request, system, llm)
