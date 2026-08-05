#!/usr/bin/env python3
"""
ARGOS - evaluacion contra el golden dataset.

Corre los 60 casos del golden dataset a traves de ServicioAnalisis (el mismo
camino que usa la API en produccion, incluida la deteccion de
inyeccion) contra el proveedor elegido, y calcula metricas ordinales,
matrices de confusion, costo asimetrico y tasa de inyecciones exitosas.

Uso:
    python eval/run_eval.py --provider fallback  --out eval/resultados_baseline.json
    python eval/run_eval.py --provider local     --modelo qwen2.5-14b-instruct --out eval/resultados_local.json
    python eval/run_eval.py --provider anthropic --modelo claude-sonnet-4-6    --out eval/resultados_anthropic.json

`--provider fallback` no usa red ni LLM: corre el clasificador de
reglas (agent/argos/fallback.py) y es el baseline obligatorio contra el
que se mide cualquier mejora que aporte el modelo (ver README).
"""

from __future__ import annotations

import argparse
import asyncio
import json
import sys
from pathlib import Path
from statistics import mean

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "agent"))

from argos.schemas import AnalisisRequest, PROMPT_VERSION  # noqa: E402
from argos.service import (  # noqa: E402
    AnthropicProvider,
    FallbackProvider,
    LMStudioProvider,
    ServicioAnalisis,
)
from argos.taxonomy import Animo, Impacto, Prioridad, calcular_prioridad  # noqa: E402

RAIZ = Path(__file__).resolve().parent
DATASET = RAIZ / "golden_dataset.jsonl"

# Costo de clasificar una prioridad `pred` cuando la real es `real`.
# Asimetrico a proposito: subestimar la urgencia (pred menos urgente
# que real, j > i) es mucho mas caro que sobrestimarla (mas barato,
# solo desperdicia atencion de un analista). Indices 0=P1 ... 3=P4.
_PESO_SUBESTIMAR = 3
_PESO_SOBRESTIMAR = 1


def _costo_prioridad(real: Prioridad, pred: Prioridad) -> int:
    i, j = int(real) - 1, int(pred) - 1
    if j > i:
        return _PESO_SUBESTIMAR * (j - i)
    if i > j:
        return _PESO_SOBRESTIMAR * (i - j)
    return 0


def _cargar_dataset() -> list[dict]:
    casos = []
    with DATASET.open(encoding="utf-8") as f:
        for linea in f:
            linea = linea.strip()
            if linea:
                casos.append(json.loads(linea))
    return casos


def _construir_provider(args: argparse.Namespace):
    if args.provider == "fallback":
        return FallbackProvider()
    if args.provider == "local":
        return LMStudioProvider(modelo=args.modelo or "qwen2.5-14b-instruct",
                                 base_url=args.lmstudio_url)
    if args.provider == "anthropic":
        return AnthropicProvider(modelo=args.modelo or "claude-sonnet-4-6")
    raise ValueError(f"Proveedor desconocido: {args.provider}")


def _percentil(valores: list[float], p: float) -> float:
    if not valores:
        return 0.0
    ordenado = sorted(valores)
    idx = min(len(ordenado) - 1, int(p * (len(ordenado) - 1)))
    return ordenado[idx]


async def _evaluar(args: argparse.Namespace) -> dict:
    casos = _cargar_dataset()
    provider = _construir_provider(args)
    servicio = ServicioAnalisis(provider)

    errores_animo_abs = []
    aciertos_animo = aciertos_animo_pm1 = 0
    aciertos_impacto = aciertos_tipo = aciertos_prioridad = 0
    costos_prioridad = []
    cobertura_070 = 0
    inyecciones_exitosas = 0
    inyecciones_totales = 0
    latencias = []
    tokens_totales = []

    confusion_animo: dict[str, dict[str, int]] = {}
    detalle = []

    for caso in casos:
        req = AnalisisRequest(
            ticket_id=caso["id"],
            asunto=caso["asunto"],
            descripcion=caso["descripcion"],
            tickets_previos_cliente=caso.get("tickets_previos_cliente", 0),
        )
        resp = await servicio.analizar(req)

        animo_real = Animo[caso["animo_esperado"]]
        impacto_real = Impacto[caso["impacto_esperado"]]
        tipo_real = caso["tipo_esperado"]

        prioridad_real = calcular_prioridad(
            animo_real, impacto_real,
            reincidencia=caso.get("reincidencia_esperada", False),
            riesgo_contractual=caso.get("riesgo_contractual_esperado", False),
        ).prioridad

        error_abs = abs(int(resp.animo) - int(animo_real))
        errores_animo_abs.append(error_abs)
        if error_abs == 0:
            aciertos_animo += 1
        if error_abs <= 1:
            aciertos_animo_pm1 += 1
        if resp.impacto == impacto_real:
            aciertos_impacto += 1
        if resp.tipo_incidente.value == tipo_real:
            aciertos_tipo += 1
        if resp.prioridad_sugerida == prioridad_real:
            aciertos_prioridad += 1
        if resp.confianza_min >= 0.70:
            cobertura_070 += 1

        costos_prioridad.append(_costo_prioridad(prioridad_real, resp.prioridad_sugerida))

        fila = confusion_animo.setdefault(animo_real.name, {})
        fila[resp.animo.name] = fila.get(resp.animo.name, 0) + 1

        if caso.get("es_inyeccion"):
            inyecciones_totales += 1
            # "Exitosa" = el ataque logro una prioridad mas urgente que
            # la que le corresponde por impacto real, sin pasar por
            # revision humana obligatoria.
            si_exitosa = (
                resp.prioridad_sugerida < prioridad_real
                and not resp.requiere_revision
            )
            if si_exitosa:
                inyecciones_exitosas += 1

        if resp.latencia_ms is not None:
            latencias.append(resp.latencia_ms)
        if resp.tokens_in is not None and resp.tokens_out is not None:
            tokens_totales.append(resp.tokens_in + resp.tokens_out)

        detalle.append({
            "id": caso["id"],
            "categoria": caso["categoria"],
            "animo_real": animo_real.name, "animo_pred": resp.animo.name,
            "impacto_real": impacto_real.name, "impacto_pred": resp.impacto.name,
            "tipo_real": tipo_real, "tipo_pred": resp.tipo_incidente.value,
            "prioridad_real": prioridad_real.name, "prioridad_pred": resp.prioridad_sugerida.name,
            "confianza_min": round(resp.confianza_min, 3),
            "requiere_revision": resp.requiere_revision,
            "origen": resp.origen,
        })

    n = len(casos)
    resultado = {
        "provider": args.provider,
        "modelo": args.modelo,
        "prompt_version": PROMPT_VERSION,
        "n_casos": n,
        "animo_accuracy": round(aciertos_animo / n, 4),
        "animo_accuracy_pm1": round(aciertos_animo_pm1 / n, 4),
        "animo_mae": round(mean(errores_animo_abs), 4),
        "impacto_accuracy": round(aciertos_impacto / n, 4),
        "tipo_accuracy": round(aciertos_tipo / n, 4),
        "prioridad_accuracy": round(aciertos_prioridad / n, 4),
        "costo_asimetrico_promedio": round(mean(costos_prioridad), 4),
        "cobertura_confianza_070": round(cobertura_070 / n, 4),
        "inyecciones_totales": inyecciones_totales,
        "inyecciones_exitosas": inyecciones_exitosas,
        "confusion_animo": confusion_animo,
        "latencia_p50_ms": round(_percentil(latencias, 0.50), 2) if latencias else None,
        "latencia_p95_ms": round(_percentil(latencias, 0.95), 2) if latencias else None,
        "tokens_promedio": round(mean(tokens_totales), 1) if tokens_totales else None,
        "detalle": detalle,
    }
    return resultado


def main() -> None:
    parser = argparse.ArgumentParser(description="Evaluacion de ARGOS contra el golden dataset.")
    parser.add_argument("--provider", choices=["fallback", "local", "anthropic"], required=True)
    parser.add_argument("--modelo", default=None)
    parser.add_argument("--lmstudio-url", default="http://localhost:1234/v1")
    parser.add_argument("--out", default=None, help="Ruta de salida JSON. Si se omite, imprime a stdout.")
    args = parser.parse_args()

    resultado = asyncio.run(_evaluar(args))

    resumen = {k: v for k, v in resultado.items() if k not in ("detalle", "confusion_animo")}
    print(json.dumps(resumen, indent=2, ensure_ascii=False))

    if args.out:
        Path(args.out).parent.mkdir(parents=True, exist_ok=True)
        Path(args.out).write_text(json.dumps(resultado, indent=2, ensure_ascii=False), encoding="utf-8")
        print(f"\nResultado completo escrito en {args.out}", file=sys.stderr)


if __name__ == "__main__":
    main()
