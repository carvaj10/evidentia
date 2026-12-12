from dataclasses import dataclass

from app.schemas.contracts import AgentName


@dataclass(frozen=True)
class AgentSpec:
    name: AgentName
    # Agents whose output this one reads, in the case workflow. Run alone (POST /agents/{agent}/run),
    # an agent works only from the evidence.
    reads: tuple[AgentName, ...] = ()
