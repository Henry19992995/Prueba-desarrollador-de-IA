"""
ARGOS - API del agente.

Nota sobre arquitectura: aqui NO se aplican las cuatro capas hexagonales.
Es deliberado y esta argumentado en docs/adr/0005-hexagonal-asimetrico.md.

En este servicio existe UNA sola sustitucion real -el proveedor de LLM- y
por eso existe UN solo puerto (LLMProvider). El resto es dominio puro sin
E/S: taxonomy, schemas y fallback no tocan la red ni el disco, y por eso
se testean sin un solo mock.

Envolver eso en repositorios, servicios de aplicacion y DTOs de frontera
agregaria archivos sin agregar capacidad de sustitucion, que es lo unico
que el patron promete.
"""

from __future__ import annotations

import logging
import os
from collections import deque
from contextlib import asynccontextmanager
from datetime import datetime, timezone

from fastapi import FastAPI, Header, HTTPException
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import JSONResponse

from argos.schemas import AnalisisRequest, AnalisisResponse
from argos.service import (
    AnthropicProvider,
    LLMProvider,
    LMStudioProvider,
    ServicioAnalisis,
)
from argos.taxonomy import UMBRAL_CONFIANZA, Animo

logging.basicConfig(
    level=os.getenv("LOG_LEVEL", "INFO"),
    format="%(asctime)s %(levelname)s [%(name)s] %(message)s",
)
log = logging.getLogger("argos.api")

# Cache de idempotencia en memoria. Suficiente para un servicio de una
# sola replica; con varias replicas esto tiene que ser Redis, y esta
# escrito aqui para no fingir que el problema no existe.
_CACHE: dict[str, AnalisisResponse] = {}
_CACHE_MAX = 2000

# Ventana deslizante para los KRIs. En produccion serian series de
# tiempo persistidas; aqui basta para exponer el endpoint /metrics.
_VENTANA: deque = deque(maxlen=1000)


def construir_provider() -> LLMProvider:
    tipo = os.getenv("LLM_PROVIDER", "anthropic").lower()
    if tipo == "local":
        return LMStudioProvider(
            modelo=os.getenv("LLM_MODEL", "qwen2.5-14b-instruct"),
            base_url=os.getenv("LMSTUDIO_BASE_URL", "http://localhost:1234/v1"),
        )
    return AnthropicProvider(modelo=os.getenv("LLM_MODEL", "claude-sonnet-4-6"))


@asynccontextmanager
async def lifespan(app: FastAPI):
    app.state.servicio = ServicioAnalisis(construir_provider())
    log.info("ARGOS listo | provider=%s", os.getenv("LLM_PROVIDER", "anthropic"))
    yield
    log.info("ARGOS detenido.")


app = FastAPI(
    title="ARGOS - Agente de triaje de tickets",
    description="Clasifica animo, impacto y tipo. La prioridad la calcula "
                "la matriz determinista, nunca el modelo.",
    version="1.2.0",
    lifespan=lifespan,
)

# El panel de metricas del frontend lee /metrics directo desde el
# navegador (no pasa por la API .NET), asi que necesita CORS. Solo GET
# y solo el origen del frontend: /analyze lo llama la API servidor a
# servidor y no requiere abrir nada mas.
app.add_middleware(
    CORSMiddleware,
    allow_origins=[os.getenv("WEB_ORIGIN", "http://localhost:3000")],
    allow_methods=["GET"],
)


@app.post("/analyze", response_model=AnalisisResponse)
async def analyze(
    req: AnalisisRequest,
    idempotency_key: str | None = Header(default=None, alias="Idempotency-Key"),
) -> AnalisisResponse:
    if idempotency_key and idempotency_key in _CACHE:
        log.info("hit de idempotencia: %s", idempotency_key)
        return _CACHE[idempotency_key]

    try:
        resultado = await app.state.servicio.analizar(req)
    except Exception as e:                      # noqa: BLE001
        # El servicio ya tiene fallback interno; si algo llega hasta aqui
        # es un fallo no contemplado y debe verse como 500, no disfrazarse.
        # El detalle queda en el log: la respuesta HTTP no expone
        # internals (rutas, stack, nombres de modulo) al llamador.
        log.exception("fallo no controlado en ticket %s", req.ticket_id)
        raise HTTPException(500, "Error interno analizando el ticket.") from e

    if idempotency_key:
        if len(_CACHE) >= _CACHE_MAX:
            _CACHE.pop(next(iter(_CACHE)))
        _CACHE[idempotency_key] = resultado

    _VENTANA.append({
        "ts": datetime.now(timezone.utc),
        "animo": int(resultado.animo),
        "conf": resultado.confianza_min,
        "origen": resultado.origen,
        "revision": resultado.requiere_revision,
        "latencia": resultado.latencia_ms or 0,
        "tokens": (resultado.tokens_in or 0) + (resultado.tokens_out or 0),
    })

    return resultado


@app.get("/health")
async def health():
    return {"status": "ok", "prompt_version": "v1.2.0"}


@app.get("/metrics")
async def metrics():
    """KRIs del agente con semaforo, en la logica de un marco de apetito
    de riesgo: no basta con que el sistema responda, tiene que responder
    dentro de umbrales acordados."""
    n = len(_VENTANA)
    if n == 0:
        return JSONResponse({"n": 0, "mensaje": "sin trafico aun"})

    baja_conf = sum(1 for r in _VENTANA if r["conf"] < UMBRAL_CONFIANZA) / n
    fallback = sum(1 for r in _VENTANA if r["origen"] == "FALLBACK") / n
    revision = sum(1 for r in _VENTANA if r["revision"]) / n
    lat = sorted(r["latencia"] for r in _VENTANA)
    p95 = lat[int(0.95 * (n - 1))]

    dist = {a.name: sum(1 for r in _VENTANA if r["animo"] == int(a)) / n
            for a in Animo}

    def semaforo(v, ambar, rojo):
        return "VERDE" if v < ambar else ("AMBAR" if v < rojo else "ROJO")

    return {
        "n": n,
        "kris": {
            "tasa_baja_confianza": {
                "valor": round(baja_conf, 4),
                "estado": semaforo(baja_conf, 0.15, 0.25)},
            "tasa_fallback": {
                "valor": round(fallback, 4),
                "estado": semaforo(fallback, 0.02, 0.05)},
            "tasa_revision_humana": {
                "valor": round(revision, 4),
                "estado": semaforo(revision, 0.20, 0.35)},
            "latencia_p95_ms": {
                "valor": p95,
                "estado": semaforo(p95, 4000, 8000)},
        },
        "distribucion_animo": {k: round(v, 4) for k, v in dist.items()},
        "tokens_promedio": round(sum(r["tokens"] for r in _VENTANA) / n, 1),
    }
