# API

Tabla de endpoints en el [README principal](../README.md#5-contratos-entre-módulos).

Cada servicio publica su documentación interactiva en `/docs`: Swagger (FastAPI) en los motores y Scalar en el backend, que además sirve el documento OpenAPI en `/openapi/v1.json`. **Persona 3** mantiene este archivo con ejemplos de petición/respuesta.

## Backend: convenciones

- JSON en **snake_case**, igual que `packages/contracts` (`case_id`, `created_at`; enums como `not_found`).
- Errores en formato Problem Details con un array `errors[]` siempre presente; cada error trae `code`, `type` y `parameters`. Los textos ES/EN de cada `code` están en `GET /api/error-catalog`.
- **Autenticación**: inicio de sesión con Google (`POST /api/auth/google`) y sesión por cookie httpOnly. Todo es privado salvo `/health`, `/docs`, `/api/error-catalog` y los endpoints de `auth`. Las peticiones POST, PUT, PATCH y DELETE llevan la cabecera `X-Evidentia-Client`. Guía completa, incluida la creación del cliente en Google Cloud: [`auth-google.md`](../apps/backend/docs/auth-google.md).
- Tiempo real con SignalR en `/hubs/cases`: el cliente invoca `JoinCase(caseId)` y recibe cada `Event` en `ReceiveCaseEvent`. Detalle en [`apps/backend/README.md`](../apps/backend/README.md).
