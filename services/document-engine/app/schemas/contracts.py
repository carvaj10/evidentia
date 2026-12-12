"""Wire models for packages/contracts (extraction.schema.json & evidence.schema.json).

All wire keys use snake_case. Input models ignore unknown fields so forward-compatible backend
changes never break extraction.
"""
from __future__ import annotations

from typing import Literal
from uuid import UUID

from pydantic import BaseModel, ConfigDict, Field

EvidenceType = Literal["pdf", "image", "whatsapp", "document", "receipt"]
FactKind = Literal["date", "amount", "party", "message", "clause", "other"]


class ExtractRequest(BaseModel):
    """POST /extract request body (extraction.schema.json#/$defs/request)."""

    model_config = ConfigDict(extra="ignore")

    evidence_id: UUID
    case_id: UUID
    storage_path: str = Field(min_length=1)
    type: EvidenceType
    content_type: str = Field(min_length=1)


class ExtractedPage(BaseModel):
    """Single extracted text page numbered from 1 (evidence.schema.json#/properties/pages)."""

    number: int = Field(ge=1)
    text: str


class EvidenceMetadata(BaseModel):
    """Normalized file metadata (evidence.schema.json#/properties/metadata)."""

    model_config = ConfigDict(extra="allow")

    author: str | None = None
    created_at: str | None = None
    pages: int | None = None
    language: str | None = None
    sha256: str | None = None
    size_bytes: int | None = None
    ocr_used: bool = False


class EvidenceFact(BaseModel):
    """Atomic extracted fact backed by page + exact quote (evidence.schema.json#/properties/facts)."""

    kind: FactKind
    value: str
    timestamp: str | None = None
    source_ref: str | None = None
    page: int | None = Field(default=None, ge=1)
    quote: str | None = None


class ExtractResponse(BaseModel):
    """POST /extract response body (extraction.schema.json#/$defs/response)."""

    pages: list[ExtractedPage]
    metadata: EvidenceMetadata = Field(default_factory=EvidenceMetadata)
    facts: list[EvidenceFact] = Field(default_factory=list)
