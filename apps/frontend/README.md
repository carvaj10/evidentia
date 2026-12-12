# Evidentia — Frontend

Módulo frontend de **Evidentia** construido con React 18, TypeScript (`strict`), Vite y Tailwind CSS v4.

## Requisitos

- Node.js 18+ (recomendado 20+)
- Backend de Evidentia accesible en `VITE_API_TARGET` (por defecto `http://127.0.0.1:5000`)

## Desarrollo y build

```bash
npm install
npm run typecheck
npm run dev
npm run build
```

## Contrato de integración con backend

- **Sesión y CSRF**: Todas las peticiones usan `credentials: 'include'` (cookie de sesión). Las mutaciones (`POST`, `PATCH`, `PUT`, `DELETE`) adjuntan automáticamente la cabecera `X-CSRF-TOKEN` leída desde cookie (`XSRF-TOKEN` / `csrf_token`) o `<meta name="csrf-token">`.
- **Subida de evidencias**: `POST /api/cases/:id/evidences` envía `FormData` sin cabecera `Content-Type` manual para preservar el boundary multipart.
- **Catálogo de errores**: `GET /api/error-catalog` (ES/EN) se carga y cachea automáticamente para resolver códigos de error del backend.
- **Tiempo real**: Cliente SignalR (`@microsoft/signalr`) conectado a `/hubs/cases` (`JoinCase` / `LeaveCase`) escuchando `EvidenceUpdated`, `AgentStatusUpdated`, `AnalysisUpdated` y `AnalysisStale`.
- **Contratos `snake_case`**: Definidos en `src/types/api.ts`.

## Sistema de diseño

- Tokens semánticos en `src/styles/tokens.css` (`@theme` de Tailwind v4). Cero valores hexadecimales sueltos en componentes.
- Familia cromática fría (azul marino, azul profundo, morado sobrio, verde azulado) reservada para estado y foco.
- Fuente única (`Inter`), cifras tabulares (`tabular-nums`), transiciones `< 300ms` con soporte para `prefers-reduced-motion`.
