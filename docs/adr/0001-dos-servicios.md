# ADR-0001 · Dos servicios: .NET para el core transaccional, Python para el agente de IA

**Estado:** aceptado

## Contexto
La prueba pide validar dominio de backend en **.NET y Python** simultaneamente, y el sistema tiene dos naturalezas de trabajo muy distintas: gestion transaccional de tickets (CRUD, maquina de estados, consistencia) y clasificacion con IA (prompting, evaluacion de modelos, metricas ordinales). Habia dos caminos: un monolito en un solo lenguaje, o dos servicios con una frontera clara.

## Decision
Dos servicios independientes que se comunican por HTTP:

- **`api-dotnet`** (.NET 8): registro de tickets, maquina de estados, persistencia (PostgreSQL vía EF Core), cola de trabajo (Redis) y el worker que orquesta el analisis. Es el sistema de registro.
- **`agent`** (Python/FastAPI): un unico endpoint (`/analyze`) que recibe texto y devuelve una clasificacion. No tiene base de datos propia ni conoce el concepto de "ticket" como entidad persistente, solo como texto a clasificar.

## Justificacion
1. **El ecosistema importa.** El tooling de evaluacion de modelos (metricas ordinales, matrices de confusion, comparacion costo/calidad entre proveedores) vive de forma natural en Python. Replicarlo en .NET habria sido reinventar herramientas que ya existen.
2. **Superficies de fallo distintas.** El agente depende de un proveedor externo (Anthropic o un modelo local) con latencia y disponibilidad variables. Aislarlo en su propio proceso significa que un timeout del LLM no bloquea el hilo que atiende el registro de tickets (ver ADR-0002).
3. **Cumple el requisito explicito de la prueba** de validar ambos lenguajes con codigo real y no trivial en cada uno, no como un ejercicio artificial de "hola mundo" en el lenguaje secundario.

## Consecuencias
**A favor:** cada servicio se despliega, escala y se prueba de forma independiente; el agente puede evaluarse (`eval/run_eval.py`) sin levantar Postgres ni Redis.

**En contra:** hay un contrato HTTP que mantener sincronizado entre ambos lados (mitigado por el job `contrato` del CI, que verifica que `PROMPT_VERSION` coincida) y una llamada de red adicional en el camino critico del analisis (mitigado con retry + circuit breaker, ver `ResiliencePolicies`).

## Alternativas descartadas
**Monolito en .NET con llamadas a un SDK de LLM.** Descartada: habria significado escribir el tooling de evaluacion desde cero en un ecosistema donde es mas debil, y no habria evidencia de dominio real en Python.

**Monolito en Python (FastAPI) con acceso a Postgres para todo.** Descartada: la maquina de estados, las transacciones y la consistencia del agregado `Ticket` son mas naturales de expresar con el sistema de tipos y el ecosistema de EF Core de .NET, y la prueba pide explicitamente evaluar .NET.
