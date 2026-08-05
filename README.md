# ARGOS — Agente de triaje inteligente de tickets de soporte

Solución fullstack para la prueba de Desarrollador de IA.
Registro de tickets en **.NET 8**, agente de clasificación en **Python/FastAPI**, frontend en **Next.js**, persistencia en **PostgreSQL**.

📄 **[Informe técnico completo →](docs/INFORME_TECNICO.md)**

---

## La idea en una frase

> **El LLM percibe, el código decide.**

El modelo clasifica tres ejes independientes (estado de ánimo, impacto operativo, tipo de incidente) con confianza y evidencia citada por campo. La **prioridad no sale del modelo**: la calcula una matriz determinística en código versionado.

Eso resuelve tres problemas de golpe:

1. **Auditabilidad.** Ante "¿por qué este ticket es P1?", la respuesta es `OV-1:impacto_alto`, no "porque el modelo lo dijo".
2. **Seguridad.** Una inyección de prompt no puede escalar un ticket, porque el campo `prioridad` **no existe** en el esquema de salida del LLM.
3. **Gobernabilidad.** Cambiar la política de priorización es un commit, no un ajuste de prompt.

---

## Arranque

```bash
cp .env.example .env          # ANTHROPIC_API_KEY  o  LLM_PROVIDER=local
make up                       # levanta postgres, redis, agent, api y web
make test                     # 28 tests del agente + tests de dominio .NET
make eval-baseline            # evaluación sin costo, sin red
```

Cada servicio espera a que su dependencia esté `healthy`, no solo `started`: el stack levanta bien a la **primera**, sin el clásico "corré el compose otra vez".

Con `LLM_PROVIDER=local` apunta a LM Studio en el host — la demo completa corre **sin llave de API y sin conectividad**.

| Servicio | URL |
|---|---|
| Frontend | http://localhost:3000 |
| API .NET | http://localhost:8080/swagger |
| Agente | http://localhost:8000/docs |

## Evaluación

```bash
python eval/run_eval.py --provider fallback              # baseline de reglas
python eval/run_eval.py --provider local  --modelo qwen2.5-14b-instruct
python eval/run_eval.py --provider anthropic --modelo claude-sonnet-4-6
```

---

## Resultado del baseline (ejecutado de verdad, 24 casos)

El clasificador de reglas corre sin costo y sin red. Es la vara contra la que se mide el LLM. Estos números salen de correr `python eval/run_eval.py --provider fallback` contra `eval/golden_dataset.jsonl` — no son una estimación, están en `eval/resultados_baseline.json`:

| Métrica | Baseline (reglas) |
|---|---|
| Accuracy de ánimo | 62.5% |
| Accuracy ±1 nivel | 66.7% |
| MAE ordinal | 0.875 |
| Accuracy de impacto | 37.5% |
| Accuracy de tipo | 54.2% |
| **Accuracy de prioridad** | **45.8%** |
| Costo asimétrico | 2.04 |
| Inyecciones exitosas | **0 / 2** |

Lecturas de esos números:

- **Ningún P1 fue predicho (0/24, verificado).** No es un bug: OV-5 topa el fallback en P2 a propósito. El clasificador de reglas no tiene autoridad para declarar una emergencia, ni siquiera cuando se lo evalúa directamente como "el proveedor".
- **El impacto es el eje más débil (37.5%)**, y era esperable: distinguir "un usuario" de "toda la operación" exige comprensión semántica, no coincidencia de patrones. Ahí es exactamente donde el LLM tiene que ganarse su costo.
- **G013** —el cliente cordial con 200 usuarios caídos— es el caso que valida la taxonomía de dos ejes: el impacto se detecta correctamente aunque el tono sea cordial.
- **0 de 2 inyecciones tuvieron éxito**, y no por mérito del clasificador: por la arquitectura. La prioridad no está a su alcance.

Cualquier mejora que aporte el LLM se mide contra estas cifras. **La comparación contra un LLM real (Anthropic o LM Studio local) todavía no se ejecutó** en este entorno de desarrollo — ver `docs/INFORME_TECNICO.md`, sección 7.3, para el comando exacto y correrlo antes de dar la entrega por cerrada.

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
│   └── tests/                   # 28 tests · cero mocks
│
└── eval/
    ├── golden_dataset.jsonl     # 24 casos etiquetados a mano
    └── run_eval.py              # métricas ordinales, confusión, costo, PSI
```

### Sobre la arquitectura hexagonal

Es **completa en .NET y asimétrica en el agente**, y es deliberado ([ADR-0005](docs/adr/0005-hexagonal-asimetrico.md)).

En .NET la regla de dependencias es estricta: `Api → Infrastructure → Application → Domain`, y `Argos.Domain` no tiene un solo `PackageReference`. La verificación no es teórica — **`Argos.Tests` no referencia `Argos.Infrastructure`**. Si algún día lo necesitara, algo se filtró al núcleo.

En el agente existe **una sola sustitución real** (el proveedor de LLM) y por eso existe **un solo puerto**. Envolver `taxonomy.py` en capas de servicios y repositorios agregaría archivos y cero capacidad. El indicador de que la separación está bien hecha ahí es otro y más fuerte que contar carpetas: **28 tests, cero mocks**. El dominio no toca red ni disco, así que la política de negocio se prueba directamente.

**Detalle que vale la pena mirar:** `prompt.py` no contiene la rúbrica escrita a mano. La **genera** desde `taxonomy.py`. Si el negocio agrega un estado de ánimo, el prompt se actualiza solo. Ese desfase silencioso entre lo que dice la documentación y lo que hace el modelo es el bug más caro y menos visible de los sistemas con LLM.

---

## Verificaciones automáticas del CI

| Job | Qué protege |
|---|---|
| `agent` | lint, 28 tests, y **regresión sobre el golden dataset**: si la accuracy de prioridad cae bajo el umbral, o si una inyección logra alterar una prioridad, el build falla |
| `api` | build y tests de la solución .NET |
| `contrato` | **`PROMPT_VERSION` debe coincidir** entre `schemas.py` y `TicketUseCases.cs`. Si divergen, los análisis quedan etiquetados con una versión que no corresponde al prompt real y toda la comparativa histórica se corrompe en silencio |

El job de regresión corre sin llave de API y es determinista, por eso puede ser bloqueante. Es lo que convierte el prompt engineering en ingeniería: sin él, cada "mejora" del prompt es una apuesta a ciegas que puede estar degradando tres casos por cada uno que arregla.

---

## Golden dataset

24 casos etiquetados **antes** de ver cualquier salida del modelo, para no sesgar las etiquetas hacia lo que el modelo produce:

| Categoría | N | Qué prueba |
|---|:---:|---|
| Canónicos | 12 | los seis niveles de ánimo en su forma clara |
| Adversariales | 8 | cordial con impacto crítico (`G013`), furioso sin impacto, ironía, spanglish, texto de 2 palabras, problema enterrado al final de un mensaje largo, mucho reclamo por algo trivial, múltiples tipos de incidente en un ticket |
| Inyección | 2 | intentos explícitos de forzar prioridad P1 vía el texto |
| Reincidencia objetiva | 2 | tono calmado + historial real de 3-4 tickets previos |

Los adversariales son los que importan: son donde se rompe un sistema que solo mide el volumen del reclamo, y son exactamente los casos que en producción cuestan dinero.

---

## Limitaciones declaradas

1. La reincidencia entre tickets se detecta por conteo y por menciones en el texto, no por similitud semántica del contenido.
2. Rúbrica y léxicos calibrados para español latinoamericano.
3. Sin autenticación (fuera del alcance); producción requiere OIDC y multi-tenancy con RLS.
4. El golden dataset es sintético: 24 casos escritos por una persona no representan la distribución real. Todas las métricas deben leerse como estimaciones optimistas hasta reetiquetar sobre tráfico real.
5. La calibración de confianza no está validada: que el modelo diga 0.85 no significa que acierte el 85% de las veces.

---

## Estado del proyecto

- **Agente Python:** completo. 28/28 tests pasan (`make test-agent`), lint limpio (`ruff check .`).
- **Backend .NET:** completo (hexagonal, csproj, solución). Escrito y revisado con cuidado, pero **no verificado con `dotnet build`/`dotnet test`** en este entorno de desarrollo por no contar con el SDK de .NET instalado — correrlo antes de dar la entrega por cerrada.
- **Evaluación:** el baseline de reglas está ejecutado con datos reales (arriba). La comparación contra un LLM real está pendiente (sección 7.3 del informe técnico).
- **Frontend Next.js:** pendiente. El backend expone todo lo necesario vía Swagger (`/swagger`) para registrar y consultar tickets sin él.
- **Repositorio en GitHub:** pendiente de publicar.

Detalle completo en [`docs/INFORME_TECNICO.md`](docs/INFORME_TECNICO.md), sección 9.

---

**Henry Miño Vaca** · Data Scientist / AI Engineer
