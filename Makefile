.PHONY: run dev test

run:
	docker build -t ops-dashboard .
	docker run --rm -p 8080:8080 ops-dashboard

dev:
	cd web && npm ci
	@dotnet run --project src/OpsDashboard.Api --urls http://localhost:5000 & \
	api_pid=$$!; trap 'kill $$api_pid 2>/dev/null || true' EXIT; \
	cd web && npm run dev

test:
	dotnet test OpsDashboard.sln
