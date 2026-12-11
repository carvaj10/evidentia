---
name: commits-convencionales
description: "Escribe mensajes de commit con el formato «tipo(ámbito): descripción» en español. Úsala siempre que vayas a crear un commit."
---

# Commits convencionales

Formato de la primera línea:

```
tipo(ámbito): descripción
```

- **tipo**: `feat` (función nueva), `fix` (corrección), `docs`, `refactor` (sin cambio de comportamiento), `test`, `perf`, `chore` (mantenimiento, dependencias), `ci`, `build`, `style` (formato).
- **ámbito** (opcional): la parte afectada, en minúsculas y corta (`cuentas`, `api`, `ci`).
- **descripción**: en español, en presente e imperativo («añade», «corrige»), sin punto final y con menos de 72 caracteres en total.

Reglas:

1. Un commit = un cambio lógico. Si el mensaje necesita «y», probablemente son dos commits.
2. El cuerpo (opcional) va tras una línea en blanco y explica el **porqué**, no el qué.
3. Un cambio incompatible lleva `!` tras el tipo (`feat(api)!: …`) y una línea `BREAKING CHANGE: …` en el cuerpo.
4. Referencia incidencias al final: `Cierra #123`.

Ejemplos:

```
feat(cuentas): continuar con Google
fix(ci): espacio en disco en Linux
docs: explica las variables de entorno en el README
```
