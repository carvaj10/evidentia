---
name: seguridad-basica
description: Comprobaciones básicas de seguridad (secretos, validación de entradas y dependencias fijadas). Úsala al tocar autenticación, datos de usuarios, dependencias o configuración.
---

# Seguridad básica

## Secretos

- Nunca escribas claves, tokens ni contraseñas en el código ni en los commits. Van en variables de entorno o en el gestor de secretos.
- `.env` y archivos de credenciales en `.gitignore`; deja un `.env.example` sin valores reales.
- Si un secreto llegó al historial, avisa: hay que revocarlo, no basta con borrarlo.
- No muestres secretos en registros ni en mensajes de error.

## Entradas

- Valida todo lo que viene de fuera (formularios, API, archivos, argumentos) en el servidor.
- Consultas parametrizadas, nunca SQL con texto concatenado.
- Escapa la salida en HTML; no uses `innerHTML` ni equivalentes con datos del usuario.
- Comandos del sistema con argumentos separados, nunca a través de un shell con texto del usuario.
- Rutas de archivo: rechaza `..` y rutas absolutas que no esperas.

## Dependencias

- Versiones fijadas (`=1.2.3` o lockfile commiteado); nada de rangos abiertos.
- Paquetes conocidos y mantenidos; desconfía de nombres parecidos a otros populares.
- Revisa los avisos (`cargo audit`, `npm audit`, `pip-audit`, `dotnet list package --vulnerable`) antes de publicar. En el backend, NuGetAudit ya rompe el build ante una vulnerabilidad conocida.

## Accesos

- Comprueba los permisos en cada endpoint, no solo en la interfaz.
- Mínimo privilegio para tokens y cuentas de servicio.
