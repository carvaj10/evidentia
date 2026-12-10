"""ai-engine — Agentes de IA: investigación, contradicciones, negociación e informes."""
from fastapi import FastAPI

app = FastAPI(title="Evidentia ai-engine", version="0.1.0")


@app.get("/health")
def health() -> dict:
    return {"status": "ok", "service": "ai-engine"}
