---
name: depurar
description: Método para depurar fallos en cuatro pasos (reproducir, aislar, arreglar y verificar). Úsala cuando algo falla, da un error o se comporta distinto de lo esperado.
---

# Depurar

## 1. Reproducir

- Consigue los pasos exactos, la entrada y el error completo (mensaje, traza, registro).
- Reprodúcelo tú. Si puedes, escribe ya una prueba que falle por ese motivo.
- Sin reproducción no hay arreglo: pide lo que falte.

## 2. Aislar

- Reduce el caso al mínimo que sigue fallando.
- Lee el código implicado antes de suponer. Formula una hipótesis y compruébala (registro temporal, depurador, `git bisect` si antes funcionaba).
- Busca la causa, no el síntoma: ¿por qué llega ese valor ahí?

## 3. Arreglar

- El cambio más pequeño que corrige la causa.
- Nada de refactorizar de paso ni de esconder el error con un `try` vacío.

## 4. Verificar

- La prueba del paso 1 pasa y el resto de la suite también.
- Repite los pasos originales a mano.
- Quita los registros temporales y explica en el commit la causa y el arreglo.

Si dos intentos seguidos fallan, para: revisa la hipótesis desde cero en vez de seguir con retoques.
