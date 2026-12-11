.PHONY: setup up down logs ps test test-backend

setup:            ## Crea .env a partir de .env.example
	@test -f .env || cp .env.example .env

up: setup         ## Levanta toda la plataforma
	docker compose up -d --build

down:             ## Para todos los servicios
	docker compose down

logs:             ## Logs en vivo (make logs s=backend para uno solo)
	docker compose logs -f $(s)

ps:               ## Estado de los servicios
	docker compose ps

test: test-backend ## Ejecuta los tests de todos los servicios
	docker compose run --rm ai-engine pytest
	docker compose run --rm document-engine pytest

test-backend:     ## Tests del backend .NET (unitarios + integración; requiere .NET 10 SDK y Docker)
	cd apps/backend && dotnet test Evidentia.slnx
