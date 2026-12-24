.PHONY: up build down logs ps
up:
	docker compose up -d --build
build:
	docker compose build
down:
	docker compose down
logs:
	docker compose logs -f app
ps:
	docker compose ps
