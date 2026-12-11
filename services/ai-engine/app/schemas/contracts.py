"""Wire models for packages/contracts (analysis-request, analysis). snake_case, like the contracts.

Inputs accept extra fields: the backend may send more than the engine uses, and that must not
turn into a 422.
"""
from datetime import datetime
from typing import Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field

AgentName = Literal["investigator", "verifier", "contractual", "negotiator", "reporter", "auditor"]
Scope = Literal["document", "case"]
Severity = Literal["info", "low", "medium", "high"]


class _Input(BaseModel):
    model_config = ConfigDict(extra="ignore")


class Page(_Input):
    number: int = Field(ge=1)
    text: str


class Evidence(_Input):
    id: UUID
    case_id: UUID
    type: str
    file_name: str
    pages: list[Page] = []


class Case(_Input):
    id: UUID
    title: str
    description: str | None = None
    status: str | None = None


class AnalysisRequest(_Input):
    scope: Scope
    case: Case
    evidences: list[Evidence]


class Citation(BaseModel):
    source: Literal["evidence", "description"]
    evidence_id: str | None = None
    page: int | None = None
    quote: str


class Finding(BaseModel):
    title: str
    detail: str | None = None
    severity: Severity
    citations: list[Citation] = []


class Contradiction(BaseModel):
    statement_a: str
    statement_b: str
    explanation: str | None = None
    citations: list[Citation] = []


class TimelineEvent(BaseModel):
    timestamp: str = Field(description="ISO 8601 date-time, e.g. 2026-03-14T00:00:00Z")
    description: str
    citations: list[Citation] = []


class Gap(BaseModel):
    title: str
    detail: str | None = None
    severity: Severity | None = None


class AgentOutput(BaseModel):
    """What a single agent writes. Also the structured-output schema sent to Claude."""

    summary: str
    confidence: float = Field(description="0 to 1: how well the evidence supports this analysis")
    findings: list[Finding] = []
    contradictions: list[Contradiction] = []
    timeline: list[TimelineEvent] = []
    gaps: list[Gap] = []


class Analysis(AgentOutput):
    """analysis.schema.json. The backend reassigns id, case_id, scope and evidence_id."""

    id: UUID
    case_id: UUID
    scope: Scope
    evidence_id: UUID | None = None
    agent: AgentName
    created_at: datetime
