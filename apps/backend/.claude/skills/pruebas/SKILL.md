---
name: pruebas
description: Escribe y ejecuta las pruebas del proyecto detectando su herramienta (cargo, npm, pytest, go…). Úsala al añadir funciones, corregir fallos o antes de un commit.
---

# Pruebas

## 1. Detecta la herramienta

| Archivo en la raíz | Ejecutar |
| --- | --- |
| `*.slnx` / `*.sln` (.NET) | `dotnet test <solución>` (aquí: `dotnet test Evidentia.slnx`) |
| `Cargo.toml` | `cargo test` |
| `package.json` | el script `test` con el gestor del lockfile (`pnpm test`, `yarn test`, `npm test`) |
| `pyproject.toml`, `pytest.ini` | `pytest` |
| `go.mod` | `go test ./...` |
| `pom.xml` / `build.gradle` | `mvn test` / `./gradlew test` |
| `Makefile` con `test:` | `make test` |

Si el README o la CI (`.github/workflows`) usan otro comando, manda ese.

En este backend, las reglas concretas (qué va en unitarias y qué en integración con Testcontainers)
están en `.claude/rules/testing.md`, con las skills `add-tests` y `add-integration-tests`.

## 2. Escribe la prueba

- Sigue la estructura y los nombres de las pruebas que ya existen.
- Un fallo corregido lleva una prueba que fallaba antes del arreglo.
- Prueba el caso normal, los bordes (vacío, límites) y los errores.
- Sin red ni rutas reales: carpetas temporales y datos de ejemplo.

## 3. Ejecuta y verifica

- Ejecuta primero solo la prueba nueva y después toda la suite, en modo de una pasada (nunca en modo observador).
- No des por buena una suite con fallos: arregla lo que rompiste o explica por qué falla lo que no es tuyo.
