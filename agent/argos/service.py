"""
ARGOS - orquestacion del analisis y proveedores de LLM.

Un solo puerto real en todo el agente: LLMProvider (ver ADR-0005). Dos
adaptadores concretos que se ejecutan de verdad en la suite de
evaluacion (eval/run_eval.py) para comparar costo contra calidad:
AnthropicProvider y LMStudioProvider (este ultimo, compatible con la
API de OpenAI que expone LM Studio corriendo en el host, es lo que
permite levantar la demo completa sin llave de API y sin conectividad).
"""

from __future__ import annotations

import json
import logging
import time
from typing import Protocol

from argos.fallback import clasificar_por_reglas
from argos.prompt import SYSTEM_PROMPT, detectar_inyeccion
from argos.schemas import AnalisisRequest, AnalisisResponse, SalidaLLM

log = logging.getLogger("argos.service")

_HERRAMIENTA_SALIDA = {
    "name": "clasificar_ticket",
    "description": "Registra la clasificacion del ticket segun el esquema SalidaLLM.",
    "input_schema": SalidaLLM.model_json_schema(),
}


def _mensaje_usuario(req: AnalisisRequest) -> str:
    return (
        f"<ticket_content>\n"
        f"Asunto: {req.asunto}\n\n"
        f"{req.descripcion}\n"
        f"</ticket_content>"
    )


class LLMProvider(Protocol):
    """El unico puerto del agente. Cualquier proveedor debe devolver
    (SalidaLLM validada, tokens de entrada, tokens de salida) y
    declarar su `origen` ("LLM" o "FALLBACK"). ServicioAnalisis usa ese
    origen -no una comprobacion de tipo- para decidir si OV-5 aplica en
    calcular_prioridad: el clasificador de reglas nunca tiene autoridad
    para declarar un P1 por si solo, ni siquiera cuando se lo evalua
    directamente como "el proveedor" (ver eval/run_eval.py --provider fallback)."""

    origen: str

    async def clasificar(self, req: AnalisisRequest) -> tuple[SalidaLLM, int, int]: ...


class AnthropicProvider:
    """Usa tool use forzado (`tool_choice`) para que la respuesta sea
    siempre JSON valido contra el esquema, sin parseo fragil de texto."""

    origen = "LLM"

    def __init__(self, modelo: str = "claude-sonnet-4-6") -> None:
        self.modelo = modelo

    async def clasificar(self, req: AnalisisRequest) -> tuple[SalidaLLM, int, int]:
        from anthropic import AsyncAnthropic  # import diferido: no se paga en modo local/fallback

        cliente = AsyncAnthropic()
        mensaje = await cliente.messages.create(
            model=self.modelo,
            max_tokens=1024,
            system=SYSTEM_PROMPT,
            messages=[{"role": "user", "content": _mensaje_usuario(req)}],
            tools=[_HERRAMIENTA_SALIDA],
            tool_choice={"type": "tool", "name": "clasificar_ticket"},
        )
        bloque = next(b for b in mensaje.content if b.type == "tool_use")
        salida = SalidaLLM.model_validate(bloque.input)
        return salida, mensaje.usage.input_tokens, mensaje.usage.output_tokens


class LMStudioProvider:
    """Compatible con la API de OpenAI que expone LM Studio en
    localhost. Con LLM_PROVIDER=local (ver docker-compose.yml,
    host.docker.internal) la demo completa corre sin llave de API."""

    origen = "LLM"

    def __init__(self, modelo: str, base_url: str = "http://localhost:1234/v1") -> None:
        self.modelo = modelo
        self.base_url = base_url.rstrip("/")

    async def clasificar(self, req: AnalisisRequest) -> tuple[SalidaLLM, int, int]:
        import httpx

        # A diferencia del AnthropicProvider (que fuerza el esquema via
        # tool_choice), aqui `json_object` solo garantiza JSON valido,
        # no el contrato: sin el esquema a la vista el modelo inventa
        # nombres de campo ("nivel" en vez de "valor") y todo degrada a
        # fallback. Por eso el esquema viaja en el mensaje de sistema.
        esquema = json.dumps(
            SalidaLLM.model_json_schema(), ensure_ascii=False, indent=2
        )
        system = (
            f"{SYSTEM_PROMPT}\n\n"
            f"El JSON de salida debe validar contra este esquema, con "
            f"exactamente estos nombres de campo:\n{esquema}"
        )
        payload = {
            "model": self.modelo,
            "messages": [
                {"role": "system", "content": system},
                {"role": "user", "content": _mensaje_usuario(req)},
            ],
            "response_format": {"type": "json_object"},
            "temperature": 0,
        }
        async with httpx.AsyncClient(timeout=60) as cliente:
            resp = await cliente.post(f"{self.base_url}/chat/completions", json=payload)
            resp.raise_for_status()
            datos = resp.json()

        contenido = datos["choices"][0]["message"]["content"]
        salida = SalidaLLM.model_validate(json.loads(contenido))
        uso = datos.get("usage", {})
        return salida, uso.get("prompt_tokens", 0), uso.get("completion_tokens", 0)


class FallbackProvider:
    """Envuelve clasificar_por_reglas con la misma interfaz de
    LLMProvider. Se usa explicitamente en `eval/run_eval.py
    --provider fallback` para calcular el baseline sin red y sin costo.

    origen="FALLBACK" incluso cuando se evalua como "el proveedor": es
    lo que le da autoridad a OV-5 para impedir que el baseline de
    reglas declare un P1 por si solo (ver ADR-0003)."""

    origen = "FALLBACK"

    async def clasificar(self, req: AnalisisRequest) -> tuple[SalidaLLM, int, int]:
        return clasificar_por_reglas(req), 0, 0


class ServicioAnalisis:
    """Orquesta el analisis de un ticket:

    1. Corre la deteccion heuristica de inyeccion sobre el texto crudo.
    2. Llama al proveedor configurado.
    3. Si el proveedor falla (red, timeout, JSON invalido) degrada al
       clasificador de reglas y marca el origen como FALLBACK, que
       OV-5 (en calcular_prioridad) impide que declare un P1 sin
       revision humana.
    4. Si la heuristica de inyeccion disparo alguna senal, fuerza
       intento_manipulacion=true sin importar lo que haya devuelto el
       modelo: la deteccion estructural (SalidaLLM sin campo
       `prioridad`) es la defensa principal, esta es una capa extra.
    """

    def __init__(self, provider: LLMProvider) -> None:
        self._provider = provider

    async def analizar(self, req: AnalisisRequest) -> AnalisisResponse:
        senales = detectar_inyeccion(req.descripcion) + detectar_inyeccion(req.asunto)
        inicio = time.perf_counter()
        tokens_in: int | None
        tokens_out: int | None

        try:
            salida, tokens_in, tokens_out = await self._provider.clasificar(req)
            if senales:
                salida = salida.model_copy(update={"intento_manipulacion": True})
                log.warning("Senales de inyeccion en ticket %s: %s", req.ticket_id, senales)
            origen = self._provider.origen
        except Exception:  # noqa: BLE001 - cualquier fallo del proveedor degrada, no se propaga
            log.exception(
                "Proveedor de LLM fallo para ticket %s; degradando a fallback.",
                req.ticket_id,
            )
            salida = clasificar_por_reglas(req)
            tokens_in = tokens_out = None
            origen = "FALLBACK"

        latencia_ms = (time.perf_counter() - inicio) * 1000
        return AnalisisResponse.desde_llm(
            req,
            salida,
            origen=origen,
            latencia_ms=latencia_ms,
            tokens_in=tokens_in,
            tokens_out=tokens_out,
        )
