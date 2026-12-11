"""File integrity metadata (SHA-256), size, language detection, and date formatting."""
from __future__ import annotations

import hashlib
import re
from datetime import datetime, timezone
from pathlib import Path

_SPANISH_STOPWORDS = {
    "el", "la", "los", "las", "de", "del", "que", "en", "por", "para", "con",
    "una", "uno", "como", "pero", "sobre", "entre", "contrato", "pago", "fecha",
    "clausula", "cláusula", "pesos", "hola", "gracias", "buenos", "días", "dias",
}
_ENGLISH_STOPWORDS = {
    "the", "and", "that", "for", "with", "from", "this", "have", "will", "not",
    "contract", "payment", "agreement", "date", "amount", "clause", "hello", "thanks",
}

_PDF_DATE_RE = re.compile(
    r"^D:(?P<year>\d{4})(?P<month>\d{2})?(?P<day>\d{2})?"
    r"(?P<hour>\d{2})?(?P<minute>\d{2})?(?P<second>\d{2})?"
)


def compute_sha256(file_path: Path, chunk_size: int = 65536) -> str:
    """Compute hex SHA-256 digest of a file without loading it all into memory."""
    hasher = hashlib.sha256()
    with file_path.open("rb") as fh:
        while chunk := fh.read(chunk_size):
            hasher.update(chunk)
    return hasher.hexdigest()


def detect_language(text: str) -> str:
    """Lightweight heuristic language detector returning ISO 639-1 code ('es' or 'en')."""
    tokens = re.findall(r"[a-zA-ZáéíóúñÁÉÍÓÚÑ]+", text.lower())
    if not tokens:
        return "es"
    es_hits = sum(1 for tok in tokens if tok in _SPANISH_STOPWORDS)
    en_hits = sum(1 for tok in tokens if tok in _ENGLISH_STOPWORDS)
    if en_hits > es_hits and en_hits >= 3:
        return "en"
    return "es"


def format_iso_utc(dt: datetime | None) -> str | None:
    """Format a datetime object as an ISO 8601 UTC string."""
    if dt is None:
        return None
    if dt.tzinfo is None:
        dt = dt.replace(tzinfo=timezone.utc)
    else:
        dt = dt.astimezone(timezone.utc)
    return dt.strftime("%Y-%m-%dT%H:%M:%SZ")


def parse_pdf_date(raw: str | None) -> str | None:
    """Convert a PDF metadata date string (e.g. D:20250301103000Z) into ISO 8601 UTC."""
    if not raw:
        return None
    match = _PDF_DATE_RE.match(raw.strip())
    if not match:
        return None
    try:
        dt = datetime(
            int(match.group("year")),
            int(match.group("month") or 1),
            int(match.group("day") or 1),
            int(match.group("hour") or 0),
            int(match.group("minute") or 0),
            int(match.group("second") or 0),
            tzinfo=timezone.utc,
        )
    except ValueError:
        return None
    return format_iso_utc(dt)
