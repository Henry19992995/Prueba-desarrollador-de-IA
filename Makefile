.PHONY: up down logs test test-agent test-api eval eval-local lint clean

up:              ## Levanta todo el stack
	docker compose up --build -d
	@echo "web http://localhost:3000 | api http://localhost:8080/swagger | agent http://localhost:8000/docs"

down:
	docker compose down

logs:
	docker compose logs -f api agent

test: test-agent test-api  ## Suite completa

test-agent:
	cd agent && python -m pytest tests/ -v

test-api:
	cd api-dotnet && dotnet test --nologo

eval:            ## Evaluacion contra el proveedor configurado
	python eval/run_eval.py --provider anthropic --out eval/resultados_anthropic.json

eval-local:      ## Evaluacion contra el modelo local via Ollama (sin costo)
	python eval/run_eval.py --provider local --modelo qwen2.5:14b --lmstudio-url http://localhost:11434/v1 --out eval/resultados_local.json

eval-baseline:   ## Baseline de reglas. Referencia obligatoria.
	python eval/run_eval.py --provider fallback --out eval/resultados_baseline.json

lint:
	cd agent && ruff check .
	cd api-dotnet && dotnet format --verify-no-changes

clean:
	docker compose down -v
	find . -type d -name __pycache__ -exec rm -rf {} + 2>/dev/null || true
