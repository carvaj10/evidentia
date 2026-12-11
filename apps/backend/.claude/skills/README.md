# Skills del backend de Evidentia

Estas skills enseñan a Claude Code **las convenciones reales de este backend**: casos de uso por
módulo sobre Wolverine (sin MediatR), Result con un catálogo de errores bilingüe, Minimal APIs en
snake_case, SignalR para el tiempo real y los dos tipos de pruebas del proyecto. Así, lo que genera
se parece a lo que escribiría el equipo.

Se adaptaron de los backends hermanos `back-api-cwpay` (estructura sin multitenancy, una base con
un schema por módulo) y `back-api-b2b` (estrategia de pruebas con mocks y Testcontainers).

## Del proyecto

| Skill | Ejemplo | Qué hace |
|---|---|---|
| **add-feature** | `/add-feature cerrar un caso` | Crea el slice completo: command o query, handler, validator, endpoint y las dos clases de pruebas |
| **add-entity** | `/add-entity Evidence con archivo, tipo y estado` | Crea entidad, errores y catálogo, eventos, repositorio, configuración EF con enums nativos y migración |
| **add-tests** | `/add-tests CloseCaseCommand` | Agrega pruebas unitarias con mocks (handlers, validators, dominio), sin base de datos |
| **add-integration-tests** | `/add-integration-tests Cases GetCases` | Agrega pruebas contra la API real con PostgreSQL y Redis en Testcontainers, incluido SignalR |
| **add-realtime-event** | `/add-realtime-event evidence.failed` | Emite un evento de caso al frontend por SignalR después del commit |
| **ca-review** | `/ca-review` | Revisa el diff contra las convenciones: límites, contratos, errores, tiempo real y pruebas |

## Genéricas (Vasto)

| Skill | Para qué |
|---|---|
| **commits-convencionales** | Mensajes `tipo(ámbito): descripción` en español |
| **depurar** | Reproducir, aislar, arreglar y verificar |
| **documentar** | Mantener el README y el CHANGELOG al día |
| **pruebas** | Detectar la herramienta de pruebas y ejecutarla |
| **revisar-cambios** | Revisar el diff antes del commit |
| **seguridad-basica** | Secretos, entradas y dependencias |

No hace falta invocarlas: Claude Code elige la skill adecuada cuando pides, por ejemplo, "agrega un
endpoint para cerrar un caso".

## Relación con las reglas

Las skills son **procedimientos** (pasos y plantillas). Las **reglas** (qué está permitido y por
qué) viven en `../rules/*.md` y se cargan solas según el archivo que se edita.

## Mantenerlas al día

Cada skill es Markdown plano. Si cambia una convención (otro mediador, otra base de pruebas, auth),
actualiza la skill y la regla **en el mismo cambio**. Las skills deben describir lo que el repo hace
de verdad: si el código y la skill no coinciden, manda el código y se corrige la skill.
