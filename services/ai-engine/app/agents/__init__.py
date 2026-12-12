"""The six agents. Each subpackage declares its AgentSpec; this module is the registry."""
from app.agents.auditor import AGENT as AUDITOR
from app.agents.contractual import AGENT as CONTRACTUAL
from app.agents.investigator import AGENT as INVESTIGATOR
from app.agents.negotiator import AGENT as NEGOTIATOR
from app.agents.reporter import AGENT as REPORTER
from app.agents.spec import AgentSpec
from app.agents.verifier import AGENT as VERIFIER

AGENTS: dict[str, AgentSpec] = {
    spec.name: spec for spec in (INVESTIGATOR, VERIFIER, CONTRACTUAL, NEGOTIATOR, REPORTER, AUDITOR)
}

__all__ = ["AGENTS", "AgentSpec"]
