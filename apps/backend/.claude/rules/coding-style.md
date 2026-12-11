---
paths:
  - "**/*.cs"
---

# Estilo de código C#

El estilo lo impone `.editorconfig` **en el build**: con `EnforceCodeStyleInBuild`,
`AnalysisMode=All` y `TreatWarningsAsErrors`, una violación rompe `dotnet build`. Esta regla
resume lo que más se repite. Ante una duda, manda el `.editorconfig`.

## Formato

- 4 espacios de indentación, **LF**, UTF-8 y salto de línea al final. Los JSON, YAML y `.csproj`
  van con 2 espacios.
- Llaves en una línea nueva (Allman) y **siempre** con llaves, aunque el bloque tenga una sola
  línea.
- Un espacio después de `if`/`for`/`foreach`/`while`, ninguno después de un cast y espacios
  alrededor de los operadores binarios.

## Namespaces y usings

```csharp
using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Data;

namespace Evidentia.Modules.Cases.Application.Cases.GetCase;
```

- El namespace es **file-scoped** (`;`) y sigue la carpeta.
- Los usings van fuera del namespace, con `System` primero y sin líneas en blanco entre grupos.
- `ImplicitUsings` está activo: no se repite `using System;` ni `System.Threading.Tasks`.

## `var`

| Caso | Regla |
|---|---|
| El tipo es evidente: `new X()`, un cast, o un factory estático `X.Create()` que devuelve `X` | `var` |
| Tipos built-in (`int`, `string`, `bool`) | tipo explícito |
| Cualquier otro caso (`await`, un factory que devuelve `Result<X>`, retorno de un método) | tipo explícito |

```csharp
var @case = Case.Create(title, description);                          // ✅ returns Case
Result<Case> result = Case.Create(title, description);                // ✅ returns Result<Case>: explicit
Result<Guid> sent = await sender.Send(command, cancellationToken);    // ✅
string title = command.Title;                                         // ✅
```

## Miembros

- Las propiedades, los accessors y las lambdas usan expression body. **Los métodos y los
  constructores usan bloque** (salvo una línea trivial, como en los repositorios).
- Se prefiere el **constructor primario** para la inyección de dependencias en handlers,
  repositorios y servicios.
- Los campos son `readonly` cuando no se reasignan, y los privados se escriben `_camelCase`.
- Se usan las keywords del lenguaje (`string`, `int`), no los tipos BCL (`String`, `Int32`).
- `this.` no se usa nunca.
- El orden de los modificadores es
  `public private protected internal static extern new virtual abstract sealed override readonly unsafe volatile async`.

## Expresiones

- `is null` / `is not null`, nunca `== null`.
- Pattern matching (`if (error is ValidationError validationError)`) y switch expressions.
- `using` simple, sin bloque: `await using DbConnection connection = ...;`.
- Collection expressions (`[]`, `[item]`) e inicializadores de objeto.
- Sin paréntesis redundantes.
- `@case`: `case` es una palabra reservada, así que la variable de un `Case` se escribe `@case`.

## Visibilidad

| Tipo | Visibilidad |
|---|---|
| Handlers de Wolverine (todos los tipos) | `public sealed` (es obligatorio) |
| Commands, queries, responses, entidades, errores, interfaces de repositorio | `public` |
| Validators, endpoints, configuraciones de EF, repositorios, implementaciones de infraestructura | `internal sealed` |
| Cualquier clase sin herencia prevista | `sealed` |

Los proyectos `*.Application` e `*.Infrastructure` ya declaran `InternalsVisibleTo` hacia sus
tests.

## Logging

- Se usa `[LoggerMessage]` (source generator) en una clase `partial`, no `logger.LogInformation($"...")`.
  El analizador CA1873/CA2254 lo exige.
- Las plantillas estructuradas van en PascalCase: `"{DbContext} has no migrations yet"`.

## Idioma

Nombres, comentarios, strings y mensajes de log van en **inglés**. Los comentarios explican el
**porqué**; el qué ya lo dice el código.

## Suprimir un warning

Último recurso. Va con `#pragma warning disable XXXX` acotado a las líneas afectadas y un
comentario que lo justifique. ❌ Nunca se baja la severidad en `.editorconfig` ni se añade un
`NoWarn` global para salir del paso.
