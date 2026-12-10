# Agentes de IA

Mantenido por **José**.

| Agente | Qué hace | Entrada | Salida |
| ------ | -------- | ------- | ------ |
| investigator | Reconstruye hechos y cronología | caso + evidencias | `Analysis.timeline`, `findings` |
| verifier | Detecta contradicciones | evidencias + hechos | `Analysis.contradictions` |
| contractual | Revisa cláusulas e incumplimientos | contratos + hechos | `findings` |
| negotiator | Propone acuerdos | análisis previos | `findings` / propuestas |
| reporter | Redacta el informe | todos los análisis | `summary` |
| auditor | Valida citas y detecta alucinaciones | todos los análisis | `findings` + `confidence` |
