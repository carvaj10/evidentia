"""OCR wrapper with image preprocessing, Tesseract primary engine, and RapidOCR fallback.

In Docker (where tesseract-ocr + tesseract-ocr-spa are installed), Tesseract is used directly.
When running locally on Windows or in CI runners without the tesseract binary, RapidOCR is used
as an automatic pure-Python ONNX fallback so OCR works reliably everywhere.
"""
from __future__ import annotations

import shutil
from functools import lru_cache
from typing import Any

from PIL import Image, ImageEnhance, ImageOps

from app.errors import unavailable
from app.normalizers import clean_text

_MIN_WIDTH_FOR_OCR = 1000


def preprocess_image(image: Image.Image) -> Image.Image:
    """Normalize EXIF orientation, upscale small screenshots, and boost contrast for OCR."""
    img = ImageOps.exif_transpose(image)
    if img.mode not in ("RGB", "L"):
        img = img.convert("RGB")

    width, height = img.size
    if width > 0 and width < _MIN_WIDTH_FOR_OCR:
        scale = min(2.5, _MIN_WIDTH_FOR_OCR / width)
        img = img.resize((int(width * scale), int(height * scale)), Image.Resampling.LANCZOS)

    gray = img.convert("L")
    enhanced = ImageEnhance.Contrast(gray).enhance(1.5)
    return enhanced


def _is_tesseract_available() -> bool:
    return shutil.which("tesseract") is not None


def _run_tesseract(image: Image.Image, lang: str) -> str:
    import pytesseract

    candidates = [lang]
    if "+" in lang:
        candidates.extend(lang.split("+"))
    if "eng" not in candidates:
        candidates.append("eng")

    last_error: Exception | None = None
    for candidate_lang in candidates:
        try:
            return pytesseract.image_to_string(
                image,
                lang=candidate_lang,
                config="--oem 3 --psm 6",
            )
        except pytesseract.TesseractError as exc:
            last_error = exc
            continue

    raise unavailable("ocr_tesseract_failed", f"Tesseract OCR failed: {last_error}")


@lru_cache(maxsize=1)
def _get_rapidocr() -> Any:
    from rapidocr_onnxruntime import RapidOCR

    return RapidOCR()


def _run_rapidocr(image: Image.Image) -> str:
    import numpy as np

    engine = _get_rapidocr()
    rgb = image.convert("RGB")
    result, _ = engine(np.array(rgb))
    if not result:
        return ""
    # Sort detected text boxes top-to-bottom, then left-to-right for natural reading order.
    ordered = sorted(result, key=lambda item: (round(item[0][0][1] / 14), item[0][0][0]))
    lines = [str(item[1]).strip() for item in ordered if len(item) >= 2 and str(item[1]).strip()]
    return "\n".join(lines)


def ocr_image(image: Image.Image, lang: str = "spa+eng") -> tuple[str, str]:
    """Run OCR on a PIL Image and return (cleaned_text, engine_name)."""
    processed = preprocess_image(image)

    if _is_tesseract_available():
        raw_text = _run_tesseract(processed, lang=lang)
        return clean_text(raw_text), "tesseract"

    try:
        raw_text = _run_rapidocr(processed)
        return clean_text(raw_text), "rapidocr"
    except ImportError as exc:
        raise unavailable(
            "ocr_engine_unavailable",
            "Neither Tesseract nor RapidOCR is available for OCR",
        ) from exc
    except Exception as exc:
        raise unavailable("ocr_runtime_error", f"OCR engine failed: {exc}") from exc
