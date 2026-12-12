"""Extractor for Word (.docx) and plain text (.txt) documents (delegates .pdf to PDF extractor)."""
from __future__ import annotations

import zipfile
from pathlib import Path

from docx import Document

from app.config import Settings
from app.errors import unprocessable, unsupported_media_type
from app.extractors.base import ExtractorOutput
from app.extractors.pdf import extract_pdf
from app.metadata import format_iso_utc
from app.normalizers import clean_text
from app.schemas.contracts import ExtractedPage


def _paginate_paragraphs(blocks: list[str], chars_per_page: int) -> list[ExtractedPage]:
    """Split text blocks into logical pages along paragraph boundaries for precise citations."""
    pages: list[ExtractedPage] = []
    current_blocks: list[str] = []
    current_len = 0

    for block in blocks:
        if not block:
            continue
        if current_blocks and (current_len + len(block) + 2) > chars_per_page:
            pages.append(ExtractedPage(number=len(pages) + 1, text="\n\n".join(current_blocks)))
            current_blocks = [block]
            current_len = len(block)
        else:
            current_blocks.append(block)
            current_len += len(block) + 2

    if current_blocks:
        pages.append(ExtractedPage(number=len(pages) + 1, text="\n\n".join(current_blocks)))

    return pages


def _read_text_with_fallback(file_path: Path) -> str:
    raw_bytes = file_path.read_bytes()
    for encoding in ("utf-8-sig", "utf-8", "cp1252", "latin-1"):
        try:
            return raw_bytes.decode(encoding)
        except UnicodeDecodeError:
            continue
    raise unprocessable("unreadable_text", "Text file encoding could not be decoded")


def extract_document(
    file_path: Path,
    content_type: str,
    settings: Settings,
) -> ExtractorOutput:
    """Extract text and metadata from .docx, .txt, or .pdf documents."""
    ext = file_path.suffix.lower()
    mime = content_type.split(";")[0].strip().lower()

    if ext == ".pdf" or mime == "application/pdf":
        return extract_pdf(file_path, settings)

    if ext == ".docx" or "wordprocessingml" in mime:
        return _extract_docx(file_path, settings)

    if ext == ".txt" or mime == "text/plain":
        text = clean_text(_read_text_with_fallback(file_path))
        if not text:
            raise unprocessable("empty_document", "Text document contains no readable text")
        blocks = [blk.strip() for blk in text.split("\n\n") if blk.strip()]
        pages = _paginate_paragraphs(blocks, settings.document_chars_per_page)
        return ExtractorOutput(pages=pages, metadata={"pages": len(pages)})

    raise unsupported_media_type(f"Unsupported document format: {ext or mime}")


def _extract_docx(file_path: Path, settings: Settings) -> ExtractorOutput:
    try:
        doc = Document(str(file_path))
    except (zipfile.BadZipFile, OSError, ValueError, KeyError) as exc:
        raise unprocessable("corrupt_docx", "DOCX file is corrupted or unreadable") from exc

    blocks: list[str] = []
    for paragraph in doc.paragraphs:
        cleaned = clean_text(paragraph.text)
        if cleaned:
            blocks.append(cleaned)

    for table in doc.tables:
        table_lines: list[str] = []
        for row in table.rows:
            cells = [clean_text(cell.text).replace("\n", " ") for cell in row.cells]
            if any(cells):
                table_lines.append(" | ".join(cells))
        if table_lines:
            blocks.append("\n".join(table_lines))

    if not blocks:
        raise unprocessable("empty_document", "DOCX file contains no readable text")

    pages = _paginate_paragraphs(blocks, settings.document_chars_per_page)

    metadata: dict[str, object] = {"pages": len(pages)}
    core = doc.core_properties
    if core.author:
        metadata["author"] = clean_text(core.author)
    if core.created:
        created_iso = format_iso_utc(core.created)
        if created_iso:
            metadata["created_at"] = created_iso

    return ExtractorOutput(pages=pages, metadata=metadata)
