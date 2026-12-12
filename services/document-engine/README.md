# Document Engine - `services/document-engine`

| Responsable | Rama | Puerto |
| ----------- | ---- | ------ |
| Persona 2 (Documentos) | `feature/document-engine` | 8002 |

Servicio **sin estado** que lee archivos desde el volumen compartido (`STORAGE_PATH`) y devuelve paginas de texto limpio, metadatos y hechos atomicos verificables conforme a [`extraction.schema.json`](../../packages/contracts/extraction.schema.json) y [`evidence.schema.json`](../../packages/contracts/evidence.schema.json).

## Endpoints

| Metodo | Ruta | Entrada | Salida |
| ------ | ---- | ------- | ------ |
| `GET` | `/health` | — | `{"status": "ok", "service": "document-engine"}` |
| `POST` | `/extract` | JSON (`evidence_id`, `case_id`, `storage_path`, `type`, `content_type`) | `ExtractResponse` (`pages[]`, `metadata`, `facts[]`) |

### Codigos de error HTTP (alineados con `DocumentEngineClient.cs`)

- `400 Bad Request`: `storage_path` invalido o intento de path traversal fuera de `STORAGE_PATH`.
- `413 Request Entity Too Large`: archivo excede `MAX_FILE_BYTES` (por defecto 50 MB).
- `415 Unsupported Media Type`: formato o tipo MIME no soportado para el `type` solicitado.
- `422 Unprocessable Entity`: archivo no encontrado, vacio, corrupto, cifrado o sin texto legible (no se reintenta).
- `503 Service Unavailable`: error temporal de ejecucion OCR (el Backend reintenta con Polly).

## Estructura del modulo

| Carpeta | Contenido |
| ------- | --------- |
| `app/schemas/` | Modelos Pydantic v2 fieles a `extraction.schema.json` y `evidence.schema.json`. |
| `app/validators/` | Validacion de ruta segura (anti path-traversal), tamano, tipo MIME y paginas unicas desde 1. |
| `app/metadata/` | Hash SHA-256, tamano en bytes, deteccion de idioma (`es`/`en`) y fechas ISO 8601. |
| `app/ocr/` | Preprocesamiento con Pillow + Tesseract (`spa+eng`) en Docker con fallback automatico a `rapidocr-onnxruntime` en entornos locales y CI sin binario Tesseract. |
| `app/extractors/pdf/` | Extraccion pagina por pagina con PyMuPDF; detecta PDFs cifrados y aplica OCR automatico en paginas escaneadas. |
| `app/extractors/images/` | Fotos y capturas (`png`, `jpg`, `jpeg`, `webp`, `tiff`, `bmp`) via OCR. |
| `app/extractors/whatsapp/` | Exportaciones `.txt` y `.zip` de WhatsApp (Android/iOS, 12h/24h, ES/EN, multilinea, eliminados y multimedia), ordenadas cronologicamente en bloques paginados. |
| `app/extractors/documents/` | `.docx` (parrafos y tablas), `.txt` y delegacion de `.pdf`. |
| `app/extractors/receipts/` | Recibos en imagen/PDF/texto con extraccion de emisor, total, fecha y referencia. |
| `app/parsers/` | Extraccion de hechos atomicos (`date`, `amount`, `party`, `clause`, `message`, `other`) con `page` y `quote` exacto. |
| `app/normalizers/` | Limpieza Unicode, normalizacion de fechas a ISO 8601, importes y nombres. |
| `app/service.py` | Orquestacion de extraccion y logging libre de PII (nunca registra nombres de archivo ni contenido extraido). |
| `scripts/` | Generador reproducible de los archivos de ejemplo en `examples/`. |

## Privacidad

Este servicio nunca escribe nombres de archivos ni texto extraido en los logs (solo registra `evidence_id`, `type`, cantidad de paginas, hechos y tiempo de ejecucion).

## Desarrollo local sin Docker

```bash
cd services/document-engine
python -m venv .venv
# Linux/macOS: source .venv/bin/activate
# Windows PowerShell: .\.venv\Scripts\Activate.ps1
pip install -r requirements.txt
uvicorn app.main:app --reload --port 8002
pytest -v
```

## Variables de entorno

| Variable | Por defecto | Descripcion |
| -------- | ----------- | ----------- |
| `STORAGE_PATH` | `/data/storage` | Carpeta raiz compartida con el Backend. |
| `MAX_FILE_BYTES` | `52428800` | Tamano maximo permitido por archivo (50 MB). |
| `OCR_LANG` | `spa+eng` | Idiomas para Tesseract cuando esta instalado. |
| `SCANNED_PAGE_MIN_CHARS` | `30` | Umbral minimo de caracteres antes de activar OCR en una pagina PDF. |
| `WHATSAPP_MESSAGES_PER_PAGE` | `40` | Cantidad de mensajes de WhatsApp agrupados por pagina. |
