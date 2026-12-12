"""PDF extractor using PyMuPDF with automatic OCR fallback for scanned pages."""
from __future__ import annotations

import io
from pathlib import Path

import pymupdf
from PIL import Image

from app.config import Settings
from app.errors import unprocessable
from app.extractors.base import ExtractorOutput
from app.metadata import parse_pdf_date
from app.normalizers import clean_text
from app.ocr import ocr_image
from app.schemas.contracts import ExtractedPage

_OCR_DPI = 200


def extract_pdf(file_path: Path, settings: Settings) -> ExtractorOutput:
    """Extract text page by page from a PDF, applying OCR on scanned pages automatically."""
    try:
        doc = pymupdf.open(file_path)
    except (pymupdf.FileDataError, RuntimeError, ValueError) as exc:
        raise unprocessable("corrupt_pdf", "PDF file is corrupted or unreadable") from exc

    try:
        if doc.is_encrypted:
            # Attempt empty-password unlock (some PDFs have print/copy restrictions only).
            if not doc.authenticate(""):
                raise unprocessable("encrypted_pdf", "PDF file is password-protected")

        if doc.page_count == 0:
            raise unprocessable("empty_pdf", "PDF file contains no pages")

        raw_meta = doc.metadata or {}
        metadata: dict[str, object] = {"pages": doc.page_count}
        if raw_meta.get("author"):
            metadata["author"] = clean_text(str(raw_meta["author"]))
        created_iso = parse_pdf_date(raw_meta.get("creationDate"))
        if created_iso:
            metadata["created_at"] = created_iso

        pages: list[ExtractedPage] = []
        ocr_used = False
        ocr_engine_name: str | None = None

        for idx in range(doc.page_count):
            pdf_page = doc.load_page(idx)
            text = clean_text(pdf_page.get_text("text") or "")

            meaningful_chars = len("".join(text.split()))
            if meaningful_chars < settings.scanned_page_min_chars:
                # Likely a scanned page or image-only PDF: render and run OCR.
                matrix = pymupdf.Matrix(_OCR_DPI / 72.0, _OCR_DPI / 72.0)
                pix = pdf_page.get_pixmap(matrix=matrix, alpha=False)
                img = Image.open(io.BytesIO(pix.tobytes("png")))
                ocr_text, engine_name = ocr_image(img, lang=settings.ocr_lang)
                if ocr_text:
                    text = ocr_text
                    ocr_used = True
                    ocr_engine_name = engine_name

            pages.append(ExtractedPage(number=idx + 1, text=text))

        if ocr_engine_name:
            metadata["ocr_engine"] = ocr_engine_name

        return ExtractorOutput(pages=pages, metadata=metadata, ocr_used=ocr_used)
    finally:
        doc.close()
