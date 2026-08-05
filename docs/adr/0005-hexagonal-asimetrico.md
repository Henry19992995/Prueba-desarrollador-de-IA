# ADR-0005 · Hexagonal completo en .NET, asimétrico en el agente

**Estado:** aceptado
**Fecha:** 2026-08

---

## Contexto

La prueba pide revisar "buenas prácticas de arquitectura". La respuesta refleja es aplicar arquitectura hexagonal a los dos servicios por igual: dominio, aplicación, puertos y adaptadores en .NET *y* en Python.

Decidimos no hacer eso, y la razón importa más que la decisión.

## Decisión

**En `api-dotnet`: hexagonal completo.**

```
Api → Infrastructure → Application → Domain
                                     (no referencia a nadie)
```

- `Argos.Domain` no tiene un solo `PackageReference`. Si algún día lo tiene, la arquitectura ya se rompió.
- Los puertos (`ITicketRepository`, `IAgentClient`, `IAnalysisQueue`) se **definen** en `Application` y se **implementan** en `Infrastructure`. La dependencia apunta hacia adentro.
- `Argos.Tests` no referencia `Argos.Infrastructure`. Esa es la verificación empírica, no la teoría: si para probar una regla de negocio hiciera falta una base de datos, la regla no estaría donde debe.

**En `agent`: un solo puerto, dominio puro, sin capas de ceremonia.**

```
main.py            adaptador de entrada (HTTP)
service.py         orquestación + LLMProvider (el único puerto)
taxonomy.py        dominio puro, sin E/S
schemas.py         contrato
fallback.py        dominio puro, sin E/S
```

## Justificación

Un puerto se paga con una indirección y se cobra en sustituibilidad. La pregunta correcta no es "¿es esto un límite del sistema?" sino **"¿hay más de una implementación real, o la habrá?"**.

En el agente hay exactamente **una** sustitución genuina: el proveedor de LLM. Y no es hipotética — existen dos adaptadores en el repositorio, `AnthropicProvider` y `LMStudioProvider`, y ambos se ejecutan de verdad en la suite de evaluación para comparar costo contra calidad. Ese puerto se ganó su lugar.

Lo demás no tiene segunda implementación ni la tendrá: no hay repositorio (el agente es sin estado), no hay una segunda taxonomía, no hay un formato alternativo de salida. Envolver `taxonomy.py` en un "servicio de dominio" con su "interfaz de dominio" agregaría tres archivos y cero capacidad.

El indicador de que la separación está bien hecha en Python es otro y es más fuerte que el conteo de carpetas: **`test_agent.py` tiene 28 pruebas y ni un solo mock.** `taxonomy`, `schemas` y `fallback` no tocan red ni disco, así que la política de negocio se prueba directamente. Si para verificar que "un cliente cordial con el servicio caído es P1" hiciera falta levantar algo, la política estaría enredada con la infraestructura — y ese es el problema que la arquitectura hexagonal viene a resolver, no las carpetas.

## Consecuencias

**A favor**
- La complejidad estructural está donde hay complejidad real: máquina de estados, invariantes, transacciones y concurrencia viven en .NET.
- El agente es legible de una sentada; un revisor entiende la taxonomía completa sin navegar cuatro capas.
- La política de negocio (matriz de prioridad) es testeable sin infraestructura en ambos servicios.

**En contra**
- Asimetría entre servicios: hay que explicarla, y por eso existe este ADR.
- Si el agente creciera hacia persistencia propia, caché distribuida o múltiples fuentes de contexto, habría que introducir puertos. El costo de hacerlo entonces es bajo precisamente porque el dominio ya está aislado de la E/S.

## Alternativas descartadas

**Hexagonal completo en ambos.** Descartada: en el agente produce indirección sin sustituibilidad. Un revisor con criterio lo lee como aplicación mecánica de un patrón, no como madurez arquitectónica — y tendría razón.

**Un solo servicio monolítico en .NET.** Descartada: el tooling de evaluación de modelos (métricas ordinales, matrices de confusión, PSI) vive en el ecosistema Python. Además la prueba pide explícitamente validar dominio en .NET *y* Python.

**Scripts sueltos en el agente, sin puerto.** Descartada: sin el puerto `LLMProvider` no habría forma de correr la evaluación contra un modelo local, y sin eso el trade-off costo/calidad sería una opinión en vez de una tabla de resultados.
