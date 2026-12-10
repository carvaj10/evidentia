# Arquitectura

Resumen en el [README principal](../README.md#2-arquitectura).

## Flujo principal

1. El usuario crea un caso en el **frontend**.
2. Sube evidencias → el **backend** guarda el archivo y lo envía al **Document Engine** (`POST /extract`).
3. El backend guarda la `Evidence` y emite `evidence.processed` por WebSocket.
4. El usuario lanza el análisis → el backend llama al **AI Engine** (`POST /workflows/case-analysis`).
5. Cada agente devuelve un `Analysis`; el backend lo guarda y emite `agent.completed`.
6. El backend genera el informe PDF y emite `report.ready`.

## Decisiones

- Almacenamiento local de archivos (`infrastructure/storage`) en lugar de S3, para ir rápido en el hackathon.
- Los motores no tienen estado ni acceso a la BD: solo el backend persiste.
- Los contratos JSON en `packages/contracts/` son la fuente de verdad.
