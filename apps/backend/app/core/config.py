"""Configuración del backend leída desde variables de entorno (ver .env.example)."""
import os

DATABASE_URL = os.getenv("DATABASE_URL", "postgresql+psycopg://evidentia:evidentia@localhost:5432/evidentia")
AI_ENGINE_URL = os.getenv("AI_ENGINE_URL", "http://localhost:8001")
DOCUMENT_ENGINE_URL = os.getenv("DOCUMENT_ENGINE_URL", "http://localhost:8002")
STORAGE_PATH = os.getenv("STORAGE_PATH", "./storage")
