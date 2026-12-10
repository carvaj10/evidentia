# Document Engine · `services/document-engine`

| Responsable | Rama | Puerto |
| ----------- | ---- | ------ |
| **Persona 2** (Documentos) | `feature/document-engine` | 8002 |

Servicio **sin estado** que recibe un archivo y devuelve una evidencia normalizada que cumple [`evidence.schema.json`](../../packages/contracts/evidence.schema.json).

## Endpoints

| Método | Ruta | Entrada | Salida |
| ------ | ---- | ------- | ------ |
| GET | `/health` | — | `{status}` ✅ hecho |
| POST | `/extract` | archivo (multipart) + `case_id` + `type` | `Evidence` |

## Carpetas

| Carpeta | Contenido |
| ------- | --------- |
| `app/extractors/pdf/` | Texto y páginas con PyMuPDF; si el PDF es escaneado, pasa a OCR |
| `app/extractors/images/` | Fotos y capturas de pantalla (vía OCR) |
| `app/extractors/whatsapp/` | Exportaciones `.txt` de WhatsApp → mensajes con autor y fecha |
| `app/extractors/documents/` | `.docx`, `.txt` y otros documentos de texto |
| `app/extractors/receipts/` | Recibos y facturas: importe, fecha, emisor |
| `app/ocr/` | Envoltorio de Tesseract (idioma `spa`) |
| `app/parsers/` | Detecta fechas, importes, nombres y cláusulas en el texto |
| `app/normalizers/` | Formatos únicos: fechas ISO 8601, importes numéricos, nombres |
| `app/validators/` | Tipo y tamaño de archivo, salida conforme al esquema |
| `app/metadata/` | Autor, fecha de creación, nº de páginas, hash SHA-256 |
| `app/schemas/` | Modelos Pydantic, copia fiel de `evidence.schema.json` |

## Tareas

- [ ] Modelo Pydantic `Evidence` en `app/schemas/`.
- [ ] `POST /extract` devolviendo un `Evidence` simulado (para desbloquear al backend).
- [ ] Extractor de PDF con PyMuPDF.
- [ ] OCR de imágenes con Tesseract.
- [ ] Parser de chats de WhatsApp.
- [ ] Extractor de recibos (importe, fecha, emisor).
- [ ] Normalizadores de fechas e importes.
- [ ] Metadatos + hash SHA-256 del archivo original.
- [ ] Archivos de ejemplo en `examples/` (contratos, recibos, conversaciones).
- [ ] Tests con los archivos de `examples/`.

## Desarrollo local sin Docker

Necesitas Tesseract instalado (`tesseract-ocr` y `tesseract-ocr-spa`).

```bash
cd services/document-engine
python -m venv .venv && source .venv/bin/activate
pip install -r requirements.txt
uvicorn app.main:app --reload --port 8002
pytest
```
