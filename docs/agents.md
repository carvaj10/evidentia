# Agentes de IA

Mantenido por **José**. Implementación y configuración en [`services/ai-engine`](../services/ai-engine/README.md).

| Agente | Qué hace | Lee a | Rellena sobre todo |
| ------ | -------- | ----- | ------------------ |
| investigator | Reconstruye hechos y cronología. Es el único que se usa por documento | — | `timeline`, `findings`, `gaps` |
| verifier | Detecta contradicciones entre documentos y con la descripción | investigator | `contradictions`, `findings` |
| contractual | Revisa cláusulas, incumplimientos y cláusulas abusivas | investigator | `findings`, `gaps` |
| negotiator | Propone 2 o 3 acuerdos, del más fuerte al de compromiso | investigator, verifier, contractual | `findings` (una propuesta cada uno) |
| reporter | Redacta el informe final | los cuatro anteriores | `summary`, `findings`, `timeline` |
| auditor | Revisa el trabajo de los demás contra la evidencia | los cuatro anteriores | `findings`, `confidence` |

Orden del análisis del caso (los de una misma columna corren en paralelo):

```
investigator ─┬─ verifier ────┬─ negotiator ─┬─ reporter
              └─ contractual ─┘              └─ auditor
```

Reglas comunes a todos ([`app/prompts/base.md`](../services/ai-engine/app/prompts/base.md)):

- Solo usan el caso y las evidencias: lo que falta se reporta como `gap`, no se inventa.
- Toda afirmación cita el fragmento literal (`quote`) con su `evidence_id` y `page`, o la descripción del caso.
- Escriben en español. Las citas se quedan en su idioma original.
