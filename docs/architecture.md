# Arquitectura

Resumen en el [README principal](../README.md#2-arquitectura).

## Flujo principal

1. El usuario crea un caso en el **frontend**.
2. Sube evidencias → el **backend** guarda el archivo y lo envía al **Document Engine** (`POST /extract`).
3. El backend guarda la `Evidence` y emite `evidence.processed` por SignalR.
4. El usuario lanza el análisis → el backend llama al **AI Engine** (`POST /workflows/case-analysis`).
5. Cada agente devuelve un `Analysis`; el backend lo guarda y emite `agent.completed`.
6. El backend genera el informe PDF y emite `report.ready`.

## Decisiones

- Archivos en disco local (`infrastructure/storage`) por defecto (`Storage:Provider=Local`). S3 ya está
  implementado (`Storage:Provider=S3`), pero falta que `document-engine` lea las evidencias desde S3.
- Los motores no tienen estado ni acceso a la BD: solo el backend persiste.
- Los contratos JSON en `packages/contracts/` son la fuente de verdad.
- Backend en .NET 10 como monolito modular (módulos `Identity`, `Cases`, `Evidences`, `Analyses`, `Reports`, un schema de PostgreSQL por módulo). Sin multitenancy: una sola base de datos.
- Tiempo real con SignalR en lugar de WebSocket crudo: reconexión y grupos por caso incluidos, y Redis como backplane para poder levantar varias instancias del backend.
- Redis también como caché distribuida del backend.
- Inicio de sesión con Google (cualquier cuenta) y sesión por cookie httpOnly emitida por el backend, sin tokens en el navegador. Cada usuario ve solo sus casos y los que le compartieron; el equipo Evidentia ve, además, estadísticas agregadas. Guía en [`auth-google.md`](../apps/backend/docs/auth-google.md).
