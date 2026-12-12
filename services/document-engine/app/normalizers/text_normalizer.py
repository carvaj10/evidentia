"""Normalizers for raw text, dates (ISO 8601), monetary amounts, and party names."""
from __future__ import annotations

import re
from datetime import datetime, timezone

import dateparser

_INVISIBLE_CHARS_RE = re.compile(r"[\u200e\u200f\u202a-\u202e\ufeff\u2060]")
_NBSP_RE = re.compile(r"[\u00a0\u202f]")
_MULTI_SPACE_RE = re.compile(r"[ \t]{2,}")
_MULTI_NEWLINE_RE = re.compile(r"\n{3,}")

_AM_PM_ES_RE = re.compile(r"\b([ap])\.\s*m\.?", re.IGNORECASE)


def clean_text(text: str) -> str:
    """Remove invisible Unicode marks and normalize line endings/spacing."""
    text = _INVISIBLE_CHARS_RE.sub("", text)
    text = _NBSP_RE.sub(" ", text)
    text = text.replace("\r\n", "\n").replace("\r", "\n")
    lines = [_MULTI_SPACE_RE.sub(" ", line).strip() for line in text.split("\n")]
    cleaned = "\n".join(lines)
    cleaned = _MULTI_NEWLINE_RE.sub("\n\n", cleaned)
    return cleaned.strip()


def normalize_meridiem(raw: str) -> str:
    """Convert Spanish 'a. m.' / 'p. m.' into 'AM' / 'PM' for reliable date parsing."""
    return _AM_PM_ES_RE.sub(lambda m: f"{m.group(1).upper()}M", raw)


def normalize_date_to_iso(raw: str, *, include_time: bool = False) -> str | None:
    """Parse a Spanish or English date string into ISO 8601 UTC (YYYY-MM-DDTHH:MM:SSZ)."""
    cleaned = normalize_meridiem(clean_text(raw))
    if not cleaned:
        return None

    parsed = dateparser.parse(
        cleaned,
        languages=["es", "en"],
        settings={
            "DATE_ORDER": "DMY",
            "PREFER_DATES_FROM": "past",
            "RETURN_AS_TIMEZONE_AWARE": True,
            "TIMEZONE": "UTC",
        },
    )
    if parsed is None:
        return None

    # Guard against implausible years parsed from random numbers (e.g. phone fragments).
    if parsed.year < 1970 or parsed.year > 2100:
        return None

    parsed_utc = parsed.astimezone(timezone.utc)
    if not include_time:
        parsed_utc = datetime(
            parsed_utc.year, parsed_utc.month, parsed_utc.day, 0, 0, 0, tzinfo=timezone.utc
        )
    return parsed_utc.strftime("%Y-%m-%dT%H:%M:%SZ")


def normalize_amount(raw: str) -> str:
    """Normalize whitespace and currency formatting for a detected monetary amount."""
    cleaned = clean_text(raw)
    cleaned = re.sub(r"\s+", " ", cleaned).strip(" .,:;")
    cleaned = re.sub(r"^\$\s+", "$", cleaned)
    return cleaned


def normalize_party_name(raw: str) -> str:
    """Normalize a person or organization name."""
    cleaned = clean_text(raw)
    cleaned = cleaned.strip(" -–—:;,.()[]{}\"'")
    cleaned = re.sub(r"\s+", " ", cleaned)
    return cleaned
