"""document-engine — Extracción, OCR y normalización de evidencias."""
from __future__ import annotations

import logging

from fastapi import FastAPI, Request
from fastapi.responses import JSONResponse

from app.config import load_settings
from app.errors import ExtractionError
from app.schemas.contracts import ExtractRequest, ExtractResponse
from app.service import run_extraction

logging.basicConfig(
    level=logging.INFO,
    format="%(asctime)s %(levelname)s [%(name)s] %(message)s",
)
logger = logging.getLogger("document-engine")

app = FastAPI(
    title="Evidentia document-engine",
    version="0.2.0",
    description="Servicio sin estado de extracción de texto, OCR y normalización de evidencias.",
)


@app.exception_handler(ExtractionError)
def handle_extraction_error(_request: Request, exc: ExtractionError) -> JSONResponse:
    logger.warning("Extraction rejected: status=%d code=%s", exc.status_code, exc.code)
    return JSONResponse(
        status_code=exc.status_code,
        content={"error": {"code": exc.code, "message": exc.message}},
    )


@app.get("/health")
def health() -> dict[str, str]:
    return {"status": "ok", "service": "document-engine"}


@app.post("/extract", response_model=ExtractResponse)
def extract(request: ExtractRequest) -> ExtractResponse:
    settings = load_settings()
    return run_extraction(request, settings)
