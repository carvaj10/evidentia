"""Shared result structure returned by all file-type extractors."""
from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any

from app.schemas.contracts import EvidenceFact, ExtractedPage


@dataclass
class ExtractorOutput:
    pages: list[ExtractedPage]
    metadata: dict[str, Any] = field(default_factory=dict)
    facts: list[EvidenceFact] = field(default_factory=list)
    ocr_used: bool = False
