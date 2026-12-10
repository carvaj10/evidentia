"""backend — API principal: casos, evidencias, persistencia y orquestación de servicios."""
from fastapi import FastAPI

app = FastAPI(title="Evidentia backend", version="0.1.0")


@app.get("/health")
def health() -> dict:
    return {"status": "ok", "service": "backend"}
