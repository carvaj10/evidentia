"""Configuration settings for document-engine loaded from environment variables."""
from __future__ import annotations

import os
from dataclasses import dataclass
from pathlib import Path


@dataclass(frozen=True)
class Settings:
    storage_path: Path
    max_file_bytes: int = 50 * 1024 * 1024  # 50 MB
    max_zip_uncompressed_bytes: int = 25 * 1024 * 1024  # 25 MB
    ocr_lang: str = "spa+eng"
    scanned_page_min_chars: int = 30
    whatsapp_messages_per_page: int = 40
    document_chars_per_page: int = 3500


def load_settings() -> Settings:
    storage_raw = os.getenv("STORAGE_PATH", "/data/storage")
    max_bytes = int(os.getenv("MAX_FILE_BYTES", str(50 * 1024 * 1024)))
    ocr_lang = os.getenv("OCR_LANG", "spa+eng")
    scanned_min = int(os.getenv("SCANNED_PAGE_MIN_CHARS", "30"))
    wa_per_page = int(os.getenv("WHATSAPP_MESSAGES_PER_PAGE", "40"))
    doc_chars = int(os.getenv("DOCUMENT_CHARS_PER_PAGE", "3500"))
    return Settings(
        storage_path=Path(storage_raw),
        max_file_bytes=max_bytes,
        ocr_lang=ocr_lang,
        scanned_page_min_chars=scanned_min,
        whatsapp_messages_per_page=wa_per_page,
        document_chars_per_page=doc_chars,
    )
