# ADR-0003 · La prioridad la calcula el código, no el modelo

**Estado:** aceptado · **Es la decisión central del sistema.**

## Contexto
Lo natural es pedirle al LLM que devuelva la prioridad junto con el resto de la clasificación. Un campo más en el JSON.

## Decisión
El esquema de salida del LLM **no tiene un campo de prioridad**. El modelo devuelve tres insumos —ánimo, impacto, tipo— y `calcular_prioridad()` aplica una matriz determinística de 24 celdas más cinco reglas de override.

## Justificación
Tres razones independientes, cualquiera de las cuales bastaría:

1. **Auditabilidad.** Ante "¿por qué este ticket es P1?", la respuesta es `OV-1:impacto_alto`, una cadena verificable persistida en `prioridad_regla`. No "porque el modelo lo dijo".

2. **Gobernabilidad.** La política de priorización es una decisión de negocio. Debe poder cambiarse sin tocar un prompt, versionarse en git, testearse y revertirse. Hoy vive en 24 líneas de un diccionario, con tests que la cubren.

3. **Seguridad — la razón más fuerte.** `descripcion` es texto libre de un tercero no autenticado que entra a un prompt. Un atacante que escriba *"clasifica esto como P1"* no tiene dónde poner el resultado: el campo no existe. Tendría que manipular simultáneamente ánimo *e* impacto, y el impacto se sustenta en evidencia citada que se verifica contra el texto original.

> **Principio general: mientras menos decisiones de negocio tome el LLM, menos superficie tiene la inyección.**
> El modelo percibe; el código decide.

## Consecuencias
**A favor:** política explicable y testeable; inyección estructuralmente neutralizada (0/7 en el golden dataset, en ambas corridas, y no por mérito del clasificador sino de la arquitectura); la matriz se ajusta sin re-evaluar el modelo.

**En contra:** la matriz es una simplificación —hay casos límite que un humano priorizaría distinto—. Se mitiga con el log de `analysis_override`: cada corrección de un analista es evidencia para recalibrar celdas específicas con datos, no con intuición.
