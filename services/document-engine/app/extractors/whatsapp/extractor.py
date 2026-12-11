"""WhatsApp chat extractor supporting .txt and .zip exports (Android & iOS, ES & EN).

Features:
- Handles iOS ([DD/MM/YYYY, HH:MM:SS] Sender: text) and Android (DD/MM/YYYY, HH:MM - Sender: text)
  in 12h (a. m. / p. m. / AM / PM) and 24h formats.
- Cleans invisible Unicode marks (LRM, NNBSP, BOM) common in WhatsApp exports.
- Preserves multiline messages, detects deleted messages and omitted media.
- Formats messages chronologically into paginated blocks (`pages[]`) so every fact quote matches
  its page verbatim for AI citation verification.
"""
from __future__ import annotations

import re
import zipfile
from dataclasses import dataclass
from pathlib import Path

from app.config import Settings
from app.errors import too_large, unprocessable, unsupported_media_type
from app.extractors.base import ExtractorOutput
from app.normalizers import clean_text, normalize_date_to_iso, normalize_party_name
from app.schemas.contracts import EvidenceFact, ExtractedPage

# Matches both iOS bracket format and Android dash format.
_IOS_MSG_RE = re.compile(
    r"^\[(?P<date>\d{1,2}[/\-.]\d{1,2}[/\-.]\d{2,4}),?\s+"
    r"(?P<time>\d{1,2}:\d{2}(?::\d{2})?(?:\s*[ap]\.?\s*m\.?)?)\]\s+"
    r"(?P<rest>.+)$",
    re.IGNORECASE,
)

_ANDROID_MSG_RE = re.compile(
    r"^(?P<date>\d{1,2}[/\-.]\d{1,2}[/\-.]\d{2,4}),?\s+"
    r"(?P<time>\d{1,2}:\d{2}(?::\d{2})?(?:\s*[ap]\.?\s*m\.?)?)\s+[-–—]\s+"
    r"(?P<rest>.+)$",
    re.IGNORECASE,
)

_DELETED_PATTERNS = (
    "se eliminó este mensaje",
    "eliminaste este mensaje",
    "this message was deleted",
    "you deleted this message",
)

_MEDIA_PATTERNS = (
    "<multimedia omitido>",
    "<media omitted>",
    "imagen omitida",
    "audio omitido",
    "video omitido",
    "documento omitido",
    "sticker omitido",
    "image omitted",
    "audio omitted",
    "video omitted",
    "document omitted",
    "(archivo adjunto)",
    "(file attached)",
)

_SYSTEM_PATTERNS = (
    "los mensajes y las llamadas están cifrados de extremo a extremo",
    "messages and calls are end-to-end encrypted",
    "creó el grupo",
    "created group",
)


@dataclass
class WhatsAppMessage:
    index: int
    raw_datetime: str
    iso_timestamp: str | None
    sender: str
    body: str
    is_deleted: bool = False
    is_media: bool = False


def _decode_bytes(data: bytes) -> str:
    for encoding in ("utf-8-sig", "utf-8", "cp1252", "latin-1"):
        try:
            return data.decode(encoding)
        except UnicodeDecodeError:
            continue
    raise unprocessable("unreadable_whatsapp", "WhatsApp export text encoding could not be decoded")


def _read_whatsapp_source(file_path: Path, content_type: str, settings: Settings) -> str:
    ext = file_path.suffix.lower()
    mime = content_type.split(";")[0].strip().lower()

    if ext == ".zip" or "zip" in mime:
        try:
            with zipfile.ZipFile(file_path, "r") as zf:
                txt_infos = [
                    info
                    for info in zf.infolist()
                    if not info.is_dir()
                    and info.filename.lower().endswith(".txt")
                    and not info.filename.startswith("__MACOSX/")
                ]
                if not txt_infos:
                    raise unprocessable(
                        "whatsapp_zip_missing_chat",
                        "ZIP archive does not contain a WhatsApp .txt chat file",
                    )

                # Prefer _chat.txt or Chat de WhatsApp*.txt; otherwise take largest .txt.
                txt_infos.sort(
                    key=lambda info: (
                        0 if "_chat.txt" in info.filename.lower() or "whatsapp" in info.filename.lower() else 1,
                        -info.file_size,
                    )
                )
                target = txt_infos[0]
                if target.file_size > settings.max_zip_uncompressed_bytes:
                    raise too_large("Uncompressed WhatsApp chat inside ZIP exceeds maximum allowed size")

                raw = zf.read(target)
                return _decode_bytes(raw)
        except zipfile.BadZipFile as exc:
            raise unprocessable("corrupt_zip", "ZIP archive is corrupted or unreadable") from exc

    if ext == ".txt" or mime == "text/plain":
        return _decode_bytes(file_path.read_bytes())

    raise unsupported_media_type(f"Unsupported WhatsApp export format: {ext or mime}")


def _parse_messages(raw_text: str) -> tuple[list[WhatsAppMessage], int]:
    cleaned = clean_text(raw_text)
    if not cleaned:
        raise unprocessable("empty_whatsapp", "WhatsApp export contains no text")

    messages: list[WhatsAppMessage] = []
    system_skipped = 0

    for line in cleaned.split("\n"):
        line_stripped = line.strip()
        if not line_stripped:
            continue

        match = _IOS_MSG_RE.match(line_stripped) or _ANDROID_MSG_RE.match(line_stripped)
        if match:
            date_part = match.group("date")
            time_part = match.group("time")
            rest = match.group("rest")
            raw_dt = f"{date_part} {time_part}"

            # Split "Sender: Message". If no colon, it's a system notification line.
            if ": " in rest:
                sender_raw, body = rest.split(": ", 1)
            elif rest.endswith(":"):
                sender_raw, body = rest[:-1], ""
            else:
                system_skipped += 1
                continue

            lower_body = body.lower().strip()
            if any(pat in lower_body for pat in _SYSTEM_PATTERNS):
                system_skipped += 1
                continue

            sender = normalize_party_name(sender_raw)
            iso_ts = normalize_date_to_iso(raw_dt, include_time=True)
            is_deleted = any(pat in lower_body for pat in _DELETED_PATTERNS)
            is_media = any(pat in lower_body for pat in _MEDIA_PATTERNS)

            messages.append(
                WhatsAppMessage(
                    index=len(messages) + 1,
                    raw_datetime=raw_dt,
                    iso_timestamp=iso_ts,
                    sender=sender or sender_raw.strip(),
                    body=body.strip(),
                    is_deleted=is_deleted,
                    is_media=is_media,
                )
            )
        elif messages:
            # Multiline continuation of the previous message.
            messages[-1].body = f"{messages[-1].body}\n{line_stripped}".strip()

    return messages, system_skipped


def _format_display_timestamp(msg: WhatsAppMessage) -> str:
    if msg.iso_timestamp:
        return msg.iso_timestamp.replace("T", " ")[:16]
    return msg.raw_datetime


def extract_whatsapp(
    file_path: Path,
    content_type: str,
    settings: Settings,
) -> ExtractorOutput:
    """Extract normalized chronological pages, metadata, and facts from a WhatsApp export."""
    raw_text = _read_whatsapp_source(file_path, content_type, settings)
    messages, system_skipped = _parse_messages(raw_text)

    if not messages:
        # Fallback: file is plain text that doesn't match WhatsApp headers; still return clean page.
        fallback_text = clean_text(raw_text)
        if not fallback_text:
            raise unprocessable("empty_whatsapp", "No readable messages found in WhatsApp export")
        return ExtractorOutput(
            pages=[ExtractedPage(number=1, text=fallback_text)],
            metadata={"pages": 1, "message_count": 0, "parser_mode": "plain_fallback"},
        )

    # Sort chronologically while preserving original order when timestamps are equal or missing.
    messages.sort(key=lambda m: (m.iso_timestamp or "9999-99-99T99:99:99Z", m.index))

    per_page = max(1, settings.whatsapp_messages_per_page)
    pages: list[ExtractedPage] = []
    facts: list[EvidenceFact] = []
    participants_seen: dict[str, tuple[int, str]] = {}

    for page_idx in range(0, len(messages), per_page):
        chunk = messages[page_idx : page_idx + per_page]
        page_num = len(pages) + 1
        rendered_lines: list[str] = []

        for msg in chunk:
            display_ts = _format_display_timestamp(msg)
            rendered_line = f"[{display_ts}] {msg.sender}: {msg.body}"
            rendered_lines.append(rendered_line)

            if msg.sender not in participants_seen:
                participants_seen[msg.sender] = (page_num, rendered_line[:240])

            facts.append(
                EvidenceFact(
                    kind="message",
                    value=f"{msg.sender}: {msg.body[:200]}",
                    timestamp=msg.iso_timestamp,
                    source_ref=f"Mensaje {msg.index}",
                    page=page_num,
                    quote=rendered_line[:300],
                )
            )

        pages.append(ExtractedPage(number=page_num, text="\n".join(rendered_lines)))

    # Prepend unique participant facts so parties are immediately visible.
    party_facts = [
        EvidenceFact(
            kind="party",
            value=sender,
            source_ref=f"Página {p_num}",
            page=p_num,
            quote=quote,
        )
        for sender, (p_num, quote) in participants_seen.items()
    ]

    dated_ts = [m.iso_timestamp for m in messages if m.iso_timestamp]
    metadata: dict[str, object] = {
        "pages": len(pages),
        "participants": list(participants_seen.keys()),
        "message_count": len(messages),
        "deleted_messages_count": sum(1 for m in messages if m.is_deleted),
        "media_omitted_count": sum(1 for m in messages if m.is_media),
        "system_messages_skipped": system_skipped,
    }
    if dated_ts:
        metadata["date_range"] = {"start": dated_ts[0], "end": dated_ts[-1]}
        metadata["created_at"] = dated_ts[0]

    return ExtractorOutput(
        pages=pages,
        metadata=metadata,
        facts=party_facts + facts,
    )
