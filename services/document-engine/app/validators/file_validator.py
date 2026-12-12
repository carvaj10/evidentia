"""Validation for extraction inputs (safe storage path, size, media type) and outputs."""
from __future__ import annotations

from pathlib import Path

from app.config import Settings
from app.errors import bad_request, too_large, unprocessable, unsupported_media_type
from app.schemas.contracts import EvidenceType, ExtractedPage

IMAGE_MIME_TYPES = {
    "image/png",
    "image/jpeg",
    "image/jpg",
    "image/webp",
    "image/tiff",
    "image/bmp",
}
IMAGE_EXTENSIONS = {".png", ".jpg", ".jpeg", ".webp", ".tif", ".tiff", ".bmp"}

DOCX_MIME_TYPES = {
    "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
}

SUPPORTED_EXTENSIONS_BY_TYPE: dict[EvidenceType, set[str]] = {
    "pdf": {".pdf"},
    "image": IMAGE_EXTENSIONS,
    "whatsapp": {".txt", ".zip"},
    "document": {".docx", ".txt", ".pdf"},
    "receipt": {".pdf", ".txt", *IMAGE_EXTENSIONS},
}

SUPPORTED_MIMES_BY_TYPE: dict[EvidenceType, set[str]] = {
    "pdf": {"application/pdf"},
    "image": IMAGE_MIME_TYPES,
    "whatsapp": {"text/plain", "application/zip", "application/x-zip-compressed"},
    "document": {"text/plain", "application/pdf", *DOCX_MIME_TYPES},
    "receipt": {"application/pdf", "text/plain", *IMAGE_MIME_TYPES},
}


def resolve_storage_path(storage_path: str, settings: Settings) -> Path:
    """Resolve a relative storage path strictly inside settings.storage_path.

    Rejects empty paths, absolute paths, null bytes, and path-traversal attempts (400).
    """
    cleaned = storage_path.strip()
    if not cleaned or "\x00" in cleaned:
        raise bad_request("invalid_storage_path", "Storage path is empty or malformed")

    normalized = cleaned.replace("\\", "/")
    if normalized.startswith("/") or (len(normalized) >= 2 and normalized[1] == ":"):
        raise bad_request("invalid_storage_path", "Storage path must be relative to storage root")

    root = settings.storage_path.resolve()
    candidate = (root / normalized).resolve()

    try:
        candidate.relative_to(root)
    except ValueError as exc:
        raise bad_request("invalid_storage_path", "Storage path escapes storage root") from exc

    return candidate


def validate_file(
    file_path: Path,
    evidence_type: EvidenceType,
    content_type: str,
    settings: Settings,
) -> int:
    """Validate file existence, non-empty size, max size, and media compatibility.

    Returns the file size in bytes.
    """
    if not file_path.exists() or not file_path.is_file():
        raise unprocessable("file_not_found", "Evidence file was not found in shared storage")

    size_bytes = file_path.stat().st_size
    if size_bytes == 0:
        raise unprocessable("empty_file", "Evidence file is empty")

    if size_bytes > settings.max_file_bytes:
        raise too_large("Evidence file exceeds the maximum allowed size")

    mime = content_type.split(";")[0].strip().lower()
    ext = file_path.suffix.lower()

    allowed_mimes = SUPPORTED_MIMES_BY_TYPE[evidence_type]
    allowed_exts = SUPPORTED_EXTENSIONS_BY_TYPE[evidence_type]

    # Accept if either MIME type or file extension matches the expected evidence type
    # (tolerant to application/octet-stream while rejecting truly unsupported formats).
    mime_ok = mime in allowed_mimes
    ext_ok = ext in allowed_exts
    if not mime_ok and not (mime == "application/octet-stream" and ext_ok):
        if not (ext_ok and mime.startswith(("text/", "image/", "application/"))):
            raise unsupported_media_type(
                f"Unsupported media type '{mime}' for evidence type '{evidence_type}'"
            )

    return size_bytes


def validate_extracted_pages(pages: list[ExtractedPage]) -> list[ExtractedPage]:
    """Guarantee pages are numbered from 1, unique, and sorted (Backend invariant)."""
    if not pages:
        raise unprocessable("no_extractable_text", "No readable text could be extracted from file")

    seen: set[int] = set()
    for page in pages:
        if page.number < 1 or page.number in seen:
            raise unprocessable("invalid_pages", "Extracted page numbers must start at 1 and be unique")
        seen.add(page.number)

    if not any(page.text.strip() for page in pages):
        raise unprocessable("no_extractable_text", "No readable text could be extracted from file")

    return sorted(pages, key=lambda p: p.number)
