-- Se ejecuta solo la primera vez que se crea el volumen de PostgreSQL.
-- Las tablas las gestiona el backend con migraciones (apps/backend/migrations).
CREATE EXTENSION IF NOT EXISTS "pgcrypto";
