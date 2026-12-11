"""Case workflow (LangGraph): every agent over the whole case, each reading the ones before it.

    investigator ─┬─ verifier ────┬─ negotiator ─┬─ reporter
                  └─ contractual ─┘              └─ auditor

Agents in the same column run in parallel: four model calls in a row instead of six, so the
workflow fits the backend's 600 s budget.
"""
import operator
from typing import Annotated, TypedDict

from langgraph.graph import END, START, StateGraph

from app.agents import AGENTS
from app.orchestrator.runner import LanguageModel, run_agent, to_analysis
from app.schemas.contracts import AgentOutput, Analysis, AnalysisRequest

ORDER = ("investigator", "verifier", "contractual", "negotiator", "reporter", "auditor")

EDGES = (
    (START, "investigator"),
    ("investigator", "verifier"),
    ("investigator", "contractual"),
    (["verifier", "contractual"], "negotiator"),  # waits for both
    ("negotiator", "reporter"),
    ("negotiator", "auditor"),
    ("reporter", END),
    ("auditor", END),
)


class CaseState(TypedDict):
    request: AnalysisRequest
    system: str
    # Parallel branches each add their own key; operator.or_ merges the dicts.
    outputs: Annotated[dict[str, AgentOutput], operator.or_]


def _node(name: str, llm: LanguageModel):
    spec = AGENTS[name]

    async def node(state: CaseState) -> dict:
        output = await run_agent(spec, state["request"], state["system"], llm, state["outputs"])
        return {"outputs": {name: output}}

    return node


def build_graph(llm: LanguageModel):
    graph = StateGraph(CaseState)

    for name in ORDER:
        graph.add_node(name, _node(name, llm))

    for source, target in EDGES:
        graph.add_edge(source, target)

    return graph.compile()


async def run_case_analysis(request: AnalysisRequest, system: str, llm: LanguageModel) -> list[Analysis]:
    state = await build_graph(llm).ainvoke({"request": request, "system": system, "outputs": {}})
    outputs: dict[str, AgentOutput] = state["outputs"]

    return [to_analysis(AGENTS[name], request, outputs[name]) for name in ORDER]
