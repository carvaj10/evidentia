---
name: documentar
description: Mantiene un README y un CHANGELOG breves y al día. Úsala al añadir una función visible, cambiar la instalación o preparar una versión.
---

# Documentar

## README

Corto y en este orden; quita lo que no aplique:

1. Qué es, en una o dos frases.
2. Requisitos e instalación (comandos copiables).
3. Uso básico con un ejemplo.
4. Configuración: variables de entorno con su significado, nunca con valores reales.
5. Cómo ejecutar las pruebas y cómo contribuir.

## CHANGELOG

Formato [Keep a Changelog](https://keepachangelog.com/es-ES/): una sección `## [Sin publicar]` arriba y, por versión, `### Añadido`, `### Cambiado`, `### Corregido`, `### Eliminado`.

- Una línea por cambio, pensada para quien usa el proyecto (no para quien lo programa).
- Al publicar, la sección «Sin publicar» pasa a `## [x.y.z] - AAAA-MM-DD`.

## Reglas

- Documenta lo que existe, no lo que se planea.
- Actualiza la documentación en el mismo commit que el cambio.
- Frases cortas; ejemplos antes que explicaciones largas.
