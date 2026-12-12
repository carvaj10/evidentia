@AGENTS.md

## Claude Code

- Las reglas de `.claude/rules/` se cargan solas según el archivo que edites (frontmatter `paths:`),
  y `general.md` siempre. Si la sesión se abrió en la raíz del monorepo y no las ves en contexto,
  léelas a mano como indica la tabla de `AGENTS.md`.
- Las skills de `.claude/skills/` se invocan con `/nombre` (`/add-feature`, `/ca-review`…) o se
  eligen solas según la tarea.
- Antes de dar algo por terminado: `dotnet build Evidentia.slnx` (0 warnings) y `dotnet test` de lo
  que tocaste.
