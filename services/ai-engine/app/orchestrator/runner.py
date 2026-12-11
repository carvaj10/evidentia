"""Runs one agent over a request and wraps its output in the Analysis contract."""
from datetime import UTC, datetime
from typing import Protocol
from uuid import uuid4

from app.agents import AgentSpec
from app.memory.case_context import render_previous
from app.prompts import load
from app.schemas.contracts import AgentOutput, Analysis, AnalysisRequest


class LanguageModel(Protocol):
    async def generate(self, context: str, instructions: str, agent: str) -> AgentOutput: ...


def system_prompt(context: str) -> str:
    """Shared rules + the case: identical for every agent of a request, so Claude caches it."""
    return f"{load('base')}\n\n{context}"


async def run_agent(
    spec: AgentSpec,
    request: AnalysisRequest,
    system: str,
    llm: LanguageModel,
    previous: dict[str, AgentOutput] | None = None,
) -> AgentOutput:
    read = {name: output for name, output in (previous or {}).items() if name in spec.reads}
    instructions = "\n\n".join(
        part
        for part in (
            load(spec.name),
            render_previous(read),
            f"Scope of this analysis: {request.scope}.",
        )
        if part
    )

    return await llm.generate(system, instructions, spec.name)


def to_analysis(spec: AgentSpec, request: AnalysisRequest, output: AgentOutput) -> Analysis:
    return Analysis(
        **output.model_dump(),
        id=uuid4(),
        case_id=request.case.id,
        scope=request.scope,
        evidence_id=request.evidences[0].id if request.scope == "document" else None,
        agent=spec.name,
        created_at=datetime.now(UTC),
    )
