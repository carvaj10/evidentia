"""Orchestration service for POST /extract.

Coordinates path/file validation, metadata hashing, type-specific extraction, atomic fact
extraction, output validation, and privacy-safe logging (never logs file names or text).
"""
from __future__ import annotations

import logging
import time

from app.config import Settings
from app.errors import unsupported_media_type
from app.extractors.base import ExtractorOutput
from app.extractors.documents import extract_document
from app.extractors.images import extract_image
from app.extractors.pdf import extract_pdf
from app.extractors.receipts import extract_receipt
from app.extractors.whatsapp import extract_whatsapp
from app.metadata import compute_sha256, detect_language
from app.parsers import extract_facts_from_pages
from app.schemas.contracts import EvidenceMetadata, ExtractRequest, ExtractResponse
from app.validators import resolve_storage_path, validate_extracted_pages, validate_file

logger = logging.getLogger("document-engine")


def run_extraction(request: ExtractRequest, settings: Settings) -> ExtractResponse:
    """Validate, extract, enrich, and return an ExtractResponse matching extraction.schema.json."""
    started = time.perf_counter()

    file_path = resolve_storage_path(request.storage_path, settings)
    size_bytes = validate_file(file_path, request.type, request.content_type, settings)
    sha256 = compute_sha256(file_path)

    output = _dispatch_extractor(request, file_path, settings)
    pages = validate_extracted_pages(output.pages)

    full_text = "\n".join(page.text for page in pages)
    language = detect_language(full_text)

    facts = extract_facts_from_pages(pages, existing_facts=output.facts)

    meta_dict = dict(output.metadata)
    meta_dict.setdefault("pages", len(pages))
    meta_dict.setdefault("language", language)
    meta_dict["sha256"] = sha256
    meta_dict["size_bytes"] = size_bytes
    meta_dict["ocr_used"] = output.ocr_used

    metadata = EvidenceMetadata(**meta_dict)

    elapsed_ms = int((time.perf_counter() - started) * 1000)
    # Privacy rule: never log file names or extracted text.
    logger.info(
        "Extracted evidence_id=%s type=%s pages=%d facts=%d ocr=%s elapsed_ms=%d",
        request.evidence_id,
        request.type,
        len(pages),
        len(facts),
        output.ocr_used,
        elapsed_ms,
    )

    return ExtractResponse(pages=pages, metadata=metadata, facts=facts)


def _dispatch_extractor(
    request: ExtractRequest,
    file_path,
    settings: Settings,
) -> ExtractorOutput:
    if request.type == "pdf":
        return extract_pdf(file_path, settings)
    if request.type == "image":
        return extract_image(file_path, settings)
    if request.type == "whatsapp":
        return extract_whatsapp(file_path, request.content_type, settings)
    if request.type == "document":
        return extract_document(file_path, request.content_type, settings)
    if request.type == "receipt":
        return extract_receipt(file_path, request.content_type, settings)

    raise unsupported_media_type(f"Unsupported evidence type: {request.type}")
