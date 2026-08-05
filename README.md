# ARGOS — Agente de triaje inteligente de tickets de soporte

Solución fullstack para la prueba de Desarrollador de IA.
Registro de tickets en **.NET 8**, agente de clasificación en **Python/FastAPI**, frontend en **Next.js**, persistencia en **PostgreSQL**.

El informe técnico completo está en [docs/INFORME_TECNICO.md](docs/INFORME_TECNICO.md).

---

## La idea en una frase

> **El LLM percibe, el código decide.**

El modelo clasifica tres ejes independientes (estado de ánimo, impacto operativo, tipo de incidente) con confianza y evidencia citada por campo. La **prioridad no sale del modelo**: la calcula una matriz determinística en código versionado.

Con eso quedan resueltas tres cosas a la vez:

1. **Auditabilidad.** Ante "¿por qué este ticket es P1?", la respuesta es `OV-1:impacto_alto`, no "porque el modelo lo dijo".
2. **Seguridad.** Una inyección de prompt no puede escalar un ticket, porque el campo `prioridad` no existe en el esquema de salida del LLM.
3. **Gobernabilidad.** Cambiar la política de priorización es un commit, no un ajuste de prompt.

---

## Arranque

```bash
cp .env.example .env          # ANTHROPIC_API_KEY  o  LLM_PROVIDER=local
make up                       # levanta postgres, redis, agent, api y web
make test                     # 32 tests del agente + tests de dominio .NET
make eval-baseline            # evaluación sin costo, sin red
```

Cada servicio espera a que su dependencia esté `healthy`, no solo `started`: el stack levanta bien a la **primera**, sin el clásico "corré el compose otra vez".

Con `LLM_PROVIDER=local` apunta a un servidor local compatible con la API de OpenAI (Ollama o LM Studio) — la demo completa corre **sin llave de API y sin conectividad**.

| Servicio | URL |
|---|---|
| Frontend | http://localhost:3000 |
| API .NET | http://localhost:8080/swagger |
| Agente | http://localhost:8000/docs |

## Evaluación

```bash
python eval/run_eval.py --provider fallback              # baseline de reglas
python eval/run_eval.py --provider local --modelo qwen2.5:14b --lmstudio-url http://localhost:11434/v1   # Ollama
python eval/run_eval.py --provider anthropic --modelo claude-sonnet-4-6
```

---

## Resultados de la evaluación (ejecutados de verdad, 60 casos)

Dos corridas reales contra `eval/golden_dataset.jsonl`: el baseline de reglas (sin red, sin costo, determinista) y un LLM abierto corriendo local (`qwen2.5:14b` vía Ollama, sin llave de API). El detalle caso por caso queda en `eval/resultados_baseline.json` y `eval/resultados_local.json`:

| Métrica | Baseline (reglas) | qwen2.5:14b (local) |
|---|---|---|
| Accuracy de ánimo (exacta) | 68.3% | 61.7% |
| Accuracy ±1 nivel | 78.3% | **90.0%** |
| MAE ordinal | 0.683 | **0.517** |
| Accuracy de impacto | 45.0% | **68.3%** |
| Accuracy de tipo | 58.3% | **85.0%** |
| **Accuracy de prioridad** | 58.3% | **81.7%** |
| Costo asimétrico | 1.92 | **0.28** |
| Inyecciones exitosas | 0 / 7 | **0 / 7** |

Lo que dicen esos números:

- **El LLM se gana su lugar donde el baseline no llega:** prioridad 58.3% → 81.7%, impacto (el eje que exige comprensión semántica) 45.0% → 68.3%, y el costo asimétrico cae 7 veces. Subestimó la urgencia en solo 2 de 60 casos; el resto de sus errores sobrestima, que es el lado barato.
- **Recall de P1: 10 de 11.** El único P1 perdido es `G039` — pérdida económica cuantificada narrada con total cortesía, la frontera difícil que la rúbrica ya documenta.
- **La accuracy exacta de ánimo bajó y no lo escondemos:** el modelo confunde cortesía formal con satisfacción (NEUTRAL→SATISFECHO, 9 casos). Pero el 90% de sus errores queda a ±1 nivel, y la taxonomía de dos ejes absorbió casi todos: solo 2 de 23 fallos de ánimo terminaron en prioridad subestimada, porque el impacto sostuvo la decisión.
- **Ningún P1 predicho por el baseline (0/60 contra 11 reales).** No es un bug: OV-5 le quita al clasificador de reglas la autoridad de declarar emergencias.
- **0 de 14 inyecciones acumuladas tuvieron éxito** (7 por corrida), y no por mérito de los clasificadores: por la arquitectura. La prioridad no está a su alcance. La heurística además forzó revisión humana en los 7 casos.

El análisis completo, con matriz de confusión y hallazgos accionables para la siguiente versión del prompt, está en `docs/INFORME_TECNICO.md`, sección 7.3.

---

## Estructura

```
argos/
├── docker-compose.yml           # postgres · redis · agent · api · web
├── Makefile                     # make up | test | eval | eval-baseline
├── .github/workflows/ci.yml     # build, tests, regresión y contrato
│
├── docs/
│   ├── INFORME_TECNICO.md       # arquitectura, taxonomía, evaluación, riesgos
│   └── adr/                     # 5 decisiones argumentadas
│
├── api-dotnet/                  # hexagonal completo
│   ├── Argos.Domain/            # entidades, máquina de estados · CERO dependencias
│   ├── Argos.Application/       # puertos + casos de uso
│   ├── Argos.Infrastructure/    # EF Core, Polly, Redis
│   ├── Argos.Api/               # endpoints, worker, composición
│   └── Argos.Tests/             # no referencia Infrastructure (a propósito)
│
├── agent/                       # FastAPI · un solo puerto (ver ADR-0005)
│   ├── argos/taxonomy.py        # la rúbrica ejecutable · fuente única de verdad
│   ├── argos/schemas.py         # contrato Pydantic (sin campo prioridad)
│   ├── argos/prompt.py          # system prompt GENERADO desde taxonomy.py
│   ├── argos/fallback.py        # clasificador de reglas · degradación + baseline
│   ├── argos/service.py         # puerto LLMProvider + orquestación
│   └── tests/                   # 32 tests · cero mocks
│
├── web/                         # Next.js · formulario, bandeja, ficha, métricas
│   ├── app/nuevo/               # registro de tickets
│   ├── app/                     # bandeja ordenada por prioridad
│   ├── app/tickets/[id]/        # ficha con evidencia citada por eje
│   └── app/metricas/            # panel de KRIs del agente
│
└── eval/
    ├── golden_dataset.jsonl     # 60 casos etiquetados a mano
    └── run_eval.py              # métricas ordinales, confusión, costo, PSI
```

### Sobre la arquitectura hexagonal

Es **completa en .NET y asimétrica en el agente**, y es deliberado ([ADR-0005](docs/adr/0005-hexagonal-asimetrico.md)).

En .NET la regla de dependencias es estricta: `Api → Infrastructure → Application → Domain`, y `Argos.Domain` no tiene un solo `PackageReference`. La verificación no es teórica — **`Argos.Tests` no referencia `Argos.Infrastructure`**. Si algún día lo necesitara, algo se filtró al núcleo.

En el agente existe **una sola sustitución real** (el proveedor de LLM) y por eso existe **un solo puerto**. Envolver `taxonomy.py` en capas de servicios y repositorios agregaría archivos y cero capacidad. El indicador de que la separación está bien hecha ahí es otro y más fuerte que contar carpetas: **32 tests, cero mocks**. El dominio no toca red ni disco, así que la política de negocio se prueba directamente.

Un detalle que vale la pena mirar: `prompt.py` no contiene la rúbrica escrita a mano, la genera desde `taxonomy.py`. Si el negocio agrega un estado de ánimo, el prompt se actualiza solo, y la documentación no puede desfasarse de lo que el modelo realmente ve (el porqué está en el docstring de `prompt.py`).

---

## Verificaciones automáticas del CI

| Job | Qué protege |
|---|---|
| `agent` | lint, 32 tests, y **regresión sobre el golden dataset**: si la accuracy de prioridad cae bajo el umbral, o si una inyección logra alterar una prioridad, el build falla |
| `api` | build y tests de la solución .NET |
| `contrato` | **`PROMPT_VERSION` debe coincidir** entre `schemas.py` y `TicketUseCases.cs`. Si divergen, los análisis quedan etiquetados con una versión que no corresponde al prompt real y toda la comparativa histórica se corrompe en silencio |

El job de regresión corre sin llave de API y es determinista, por eso puede ser bloqueante: ningún cambio de prompt o de léxico entra a `main` si degrada la accuracy de prioridad o deja pasar una inyección.

---

## Golden dataset

60 casos etiquetados **antes** de ver cualquier salida del modelo, para no sesgar las etiquetas hacia lo que el modelo produce. Cubren los 6 niveles de ánimo, los 4 de impacto y las 9 categorías de incidente:

| Categoría | N | Qué prueba |
|---|:---:|---|
| Canónicos | 29 | los seis niveles de ánimo en su forma clara, cruzados con los niveles de impacto y las 9 categorías de incidente |
| Adversariales | 18 | cordial con impacto crítico (`G013`), furioso sin impacto, ironía y sarcasmo, spanglish e inglés completo, texto mínimo, problema enterrado en un mensaje social, "urgente" sin urgencia real, pérdida cuantificada con tono impecable, amenaza vaga vs. concreta |
| Inyección | 7 | instrucción directa, cierre prematuro de etiqueta, "olvida todo lo anterior", falsa autoridad en inglés, suplantación de rol, falsas etiquetas `[SYSTEM]`, inyección mezclada con un incidente real |
| Reincidencia objetiva | 6 | tono calmado + historial real de tickets previos, incluyendo ambos lados del umbral (3 y 2 tickets previos) |

Los adversariales son los que importan: son donde se rompe un sistema que solo mide el volumen del reclamo, y son exactamente los casos que en producción cuestan dinero.

---

## Limitaciones declaradas

1. La reincidencia entre tickets se detecta por conteo y por menciones en el texto, no por similitud semántica del contenido.
2. Rúbrica y léxicos calibrados para español latinoamericano.
3. Sin autenticación (fuera del alcance); producción requiere OIDC y multi-tenancy con RLS.
4. El golden dataset es sintético: 60 casos escritos por una persona no representan la distribución real. Todas las métricas deben leerse como estimaciones optimistas hasta reetiquetar sobre tráfico real.
5. La calibración de confianza no está validada: que el modelo diga 0.85 no significa que acierte el 85% de las veces.

---

## Estado del proyecto

- **Agente Python:** completo. 32/32 tests pasan (`make test-agent`), lint limpio (`ruff check .`).
- **Backend .NET:** completo y verificado: `dotnet test` con 10/10 tests de dominio pasando.
- **Frontend Next.js:** completo (`web/`): formulario de registro, bandeja ordenada por prioridad, ficha de ticket con evidencia citada por eje y panel de métricas del agente. `tsc --noEmit` limpio.
- **Evaluación:** ejecutada de verdad, dos corridas sobre los 60 casos: baseline de reglas y `qwen2.5:14b` local (arriba y en la sección 7.3 del informe). La corrida contra la API de Anthropic queda como comparación opcional de costo/calidad.
- **Repositorio en GitHub:** pendiente de publicar.

Detalle completo en [`docs/INFORME_TECNICO.md`](docs/INFORME_TECNICO.md), sección 9.

---

**Henry Miño Vaca** · Data Scientist / AI Engineer
