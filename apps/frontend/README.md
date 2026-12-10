# Frontend · `apps/frontend`

| Responsable | Rama | Puerto |
| ----------- | ---- | ------ |
| **Persona 4** (Frontend) | `feature/frontend` | 3000 |

Interfaz web en React + TypeScript + Vite + Tailwind. Solo habla con el backend (`VITE_API_URL`).

## Carpetas

| Carpeta | Contenido |
| ------- | --------- |
| `src/components/` | Componentes reutilizables (y los de shadcn/ui en `components/ui/`) |
| `src/pages/` | Una página por ruta |
| `src/layouts/` | Estructura común (barra lateral, cabecera) |
| `src/hooks/` | Hooks propios (`useCase`, `useCaseEvents`…) |
| `src/services/` | Cliente de la API REST y del WebSocket |
| `src/stores/` | Estado global |
| `src/types/` | Tipos TypeScript a partir de `packages/contracts/` |
| `src/features/cases/` | Lista, creación y detalle de casos |
| `src/features/evidences/` | Subida y visor de evidencias |
| `src/features/timeline/` | Cronología de los hechos |
| `src/features/agents/` | Panel de progreso y resultados de los agentes |
| `src/features/negotiation/` | Propuestas del agente negociador |
| `src/features/reports/` | Vista previa y descarga del informe |
| `src/assets/` | Imágenes, iconos, fuentes |

## Tareas

- [ ] Inicializar shadcn/ui (`npx shadcn@latest init`) y el enrutado.
- [ ] Layout general y navegación.
- [ ] Tipos en `src/types/` según los contratos.
- [ ] Mocks en `src/services/` mientras el backend no esté listo.
- [ ] Lista y detalle de casos.
- [ ] Subida de evidencias (arrastrar y soltar) con su estado.
- [ ] Cronología.
- [ ] Panel de agentes con progreso en vivo por WebSocket.
- [ ] Vista de negociación.
- [ ] Vista y descarga del informe.
- [ ] Cambiar los mocks por la API real.
- [ ] Preparar el guion de la demo.

## Desarrollo local sin Docker

```bash
cd apps/frontend
npm install
npm run dev     # http://localhost:3000
```
