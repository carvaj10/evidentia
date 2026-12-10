.PHONY: setup up down logs ps test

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

test:             ## Ejecuta los tests de los servicios Python
	docker compose run --rm backend pytest
	docker compose run --rm ai-engine pytest
	docker compose run --rm document-engine pytest
