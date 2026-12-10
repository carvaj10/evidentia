"""document-engine — Extracción, OCR y normalización de evidencias."""
from fastapi import FastAPI

app = FastAPI(title="Evidentia document-engine", version="0.1.0")


@app.get("/health")
def health() -> dict:
    return {"status": "ok", "service": "document-engine"}
