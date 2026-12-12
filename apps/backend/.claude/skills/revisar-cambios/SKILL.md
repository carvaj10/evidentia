---
name: revisar-cambios
description: Revisa el diff antes de hacer commit (errores, restos de depuración, secretos y pruebas). Úsala antes de cada commit o cuando te pidan revisar código.
---

# Revisar cambios antes del commit

1. Mira qué vas a subir: `git status` y `git diff --staged` (o `git diff` si no hay nada preparado).
2. Recorre cada archivo y comprueba:
   - El cambio hace lo que se pidió y nada más (sin refactorizaciones de paso).
   - No quedan restos: `console.log`, `Console.WriteLine`, `dbg!`, `print` de depuración, código comentado, `TODO` nuevos sin explicar.
   - No hay secretos, tokens, rutas personales ni archivos generados (`dist/`, `target/`, `bin/`, `obj/`, `.env`).
   - Los errores se manejan; nada falla en silencio.
   - Nombres claros y el estilo del resto del proyecto.
   - Hay pruebas para lo nuevo o lo corregido.
3. Ejecuta el formateador, el linter y las pruebas del proyecto (ver la skill `pruebas`).
4. En el backend, para las convenciones de arquitectura usa además la skill `ca-review`.
5. Si algo no cuadra, arréglalo antes del commit o avisa con una lista breve: archivo, línea y problema.

Resultado: un resumen de pocas líneas con lo revisado y lo que queda pendiente.
