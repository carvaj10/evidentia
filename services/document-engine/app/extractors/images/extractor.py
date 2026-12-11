"""Image extractor using Pillow + OCR (Tesseract primary, RapidOCR fallback)."""
from __future__ import annotations

from pathlib import Path

from PIL import Image, UnidentifiedImageError

from app.config import Settings
from app.errors import unprocessable
from app.extractors.base import ExtractorOutput
from app.ocr import ocr_image
from app.schemas.contracts import ExtractedPage


def extract_image(file_path: Path, settings: Settings) -> ExtractorOutput:
    """Open an image file, validate integrity, and run OCR."""
    try:
        with Image.open(file_path) as img:
            img.load()
            width, height = img.size
            img_format = img.format or file_path.suffix.lstrip(".").upper()
            text, engine_name = ocr_image(img, lang=settings.ocr_lang)
    except (UnidentifiedImageError, OSError, ValueError) as exc:
        raise unprocessable("corrupt_image", "Image file is corrupted or unreadable") from exc

    if not text.strip():
        raise unprocessable("no_extractable_text", "No readable text detected in image")

    return ExtractorOutput(
        pages=[ExtractedPage(number=1, text=text)],
        metadata={
            "pages": 1,
            "image_width": width,
            "image_height": height,
            "image_format": img_format,
            "ocr_engine": engine_name,
        },
        ocr_used=True,
    )
