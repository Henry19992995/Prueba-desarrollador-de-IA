# ADR-0002 · El registro responde antes de que el agente analice el ticket

**Estado:** aceptado

## Contexto
Un ticket se puede registrar en milisegundos (una escritura a Postgres). Clasificarlo con un LLM toma segundos y depende de un servicio externo que puede estar lento, saturado o caido. Si `POST /tickets` esperara al analisis para responder, la disponibilidad del registro quedaria atada a la disponibilidad del proveedor de IA — el peor tipo de acoplamiento, porque convierte una falla de un tercero en una falla del negocio.

## Decision
`RegisterTicketHandler` (ver `TicketUseCases.cs`) persiste el ticket, lo encola en Redis (`IAnalysisQueue`) y responde de inmediato con el numero de ticket. Un `BackgroundService` (`AnalysisWorker`) consume esa cola en un proceso separado del ciclo request/response y ejecuta `AnalyzeTicketHandler`, que llama al agente y adjunta el resultado via `Ticket.AdjuntarAnalisis`.

```
POST /tickets → persistir → encolar → responder al cliente   (rapido, sin IA)
AnalysisWorker → desencolar → llamar al agente → adjuntar    (asincrono, con IA)
```

## Justificacion
1. **El analisis enriquece, no resuelve.** Un ticket sin analisis sigue siendo un ticket valido y visible para un analista; el estado de animo y la prioridad son metadata que mejora el triaje, no una condicion de existencia. `Ticket.AdjuntarAnalisis` lo dice explicitamente en su comentario: "el ticket vuelve a Abierto ya triado", nunca lo bloquea antes.
2. **Aislar la falla externa.** Si el agente esta caido, el registro sigue funcionando al 100%; los tickets se acumulan en la cola y se analizan cuando el agente vuelve. Sin esta decision, una caida del agente seria una caida completa del sistema.
3. **Idempotencia gratuita.** `Ticket.YaAnalizadoCon(promptVersion)` evita volver a pagar el LLM si el worker reprocesa un ticket (por ejemplo tras un reinicio) que ya fue analizado con la version de prompt vigente.

## Consecuencias
**A favor:** disponibilidad del registro desacoplada de la disponibilidad del agente; el LLM nunca esta en el camino critico de la respuesta al usuario que crea el ticket.

**En contra:** hay una ventana de tiempo (tipicamente segundos) en la que un ticket existe sin clasificar. La bandeja priorizada debe manejar ese estado explicitamente (un ticket "recien creado, sin analisis" se muestra, no se oculta). Tambien introduce Redis como pieza de infraestructura adicional, justificada porque el volumen y el patron de la cola (un solo consumidor logico, sin necesidad de particionado) no ameritan algo mas pesado como Kafka.

## Alternativas descartadas
**Llamar al agente sincronamente dentro de `POST /tickets`.** Descartada por la razon central de este ADR: ata la disponibilidad del registro a un tercero.

**Cola gestionada (SQS, Service Bus) en vez de Redis.** Descartada para el alcance de esta prueba: Redis ya esta en el stack para otros usos potenciales (cache) y el patron de la cola es simple (una lista, un productor multiple, un consumidor). Si el volumen creciera, el reemplazo natural es Redis Streams o una cola gestionada, sin tocar el puerto `IAnalysisQueue`.
