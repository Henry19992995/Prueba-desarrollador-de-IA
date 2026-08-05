"""
ARGOS - clasificador de reglas (fallback).

Se activa cuando el proveedor de LLM configurado falla, no responde, o
no esta disponible (modo demo sin red). Su unico trabajo es sostener el
servicio: todo ticket debe salir triado, aunque sea con baja confianza.

Nunca reemplaza el criterio del modelo, y por diseno jamas alcanza
UMBRAL_CONFIANZA: /metrics y calcular_prioridad (via OV-5) siempre lo
tratan como una senal debil que exige revision humana antes de tocar
P1 (ver ADR-0003 y test_el_fallback_no_puede_declarar_un_p1 en
taxonomy). Tambien es el baseline contra el que se mide cualquier
mejora que aporte el LLM (ver eval/run_eval.py y README).
"""

from __future__ import annotations

import re

from argos.schemas import (
    AnalisisRequest,
    AnimoClasificado,
    ImpactoClasificado,
    SalidaLLM,
    TipoClasificado,
)
from argos.taxonomy import Animo, Impacto, TipoIncidente

# Confianza fija, deliberadamente por debajo de UMBRAL_CONFIANZA (0.70):
# un clasificador de patrones no debe poder "engañar" al sistema
# reportandose a si mismo como confiable.
_CONFIANZA_FALLBACK = 0.40

_LEXICO_ANIMO: list[tuple[Animo, re.Pattern[str]]] = [
    (Animo.CRITICO, re.compile(
        r"\b(cancelar\s+el\s+servicio|demanda|acci[oó]n\s+legal|abogados|"
        r"emergencia|inaceptable)\b", re.IGNORECASE)),
    (Animo.FRUSTRADO, re.compile(
        r"\b(otra\s+vez|de\s+nuevo|tercera\s+vez|nuevamente|"
        r"sigue\s+sin\s+funcionar|ya\s+report[eé])\b", re.IGNORECASE)),
    (Animo.MOLESTO, re.compile(
        r"\b(mal\s+servicio|p[eé]simo|terrible|molest\w*|indignante|"
        r"inadmisible)\b", re.IGNORECASE)),
    (Animo.PREOCUPADO, re.compile(
        r"\b(preocupa\w*|inquieta\w*|no\s+estoy\s+segur\w*|"
        r"podr[ií]a\s+afectar)\b", re.IGNORECASE)),
    (Animo.SATISFECHO, re.compile(
        r"\b(gracias|excelente|buen\s+trabajo|conforme|muy\s+bien)\b",
        re.IGNORECASE)),
]

_LEXICO_IMPACTO: list[tuple[Impacto, re.Pattern[str]]] = [
    (Impacto.I3_ALTO, re.compile(
        r"\b(toda\s+la\s+operaci[oó]n|todos\s+los\s+usuarios|"
        r"nada\s+funciona|totalmente\s+ca[ií]do)\b", re.IGNORECASE)),
    (Impacto.I2_MEDIO, re.compile(
        r"\b(varios\s+usuarios|varias\s+[aá]reas|intermitente)\b",
        re.IGNORECASE)),
    (Impacto.I1_BAJO, re.compile(
        r"\b(un\s+usuario|un\s+caso\s+puntual|no\s+es\s+urgente)\b",
        re.IGNORECASE)),
]

_LEXICO_TIPO: list[tuple[TipoIncidente, re.Pattern[str]]] = [
    (TipoIncidente.INDISPONIBILIDAD, re.compile(
        r"\b(ca[ií]do|no\s+carga|no\s+responde|fuera\s+de\s+servicio)\b",
        re.IGNORECASE)),
    (TipoIncidente.PROBLEMA_ACCESO, re.compile(
        r"\b(no\s+puedo\s+(ingresar|acceder|entrar)|contrase[nñ]a|login)\b",
        re.IGNORECASE)),
    (TipoIncidente.ERROR_DATOS, re.compile(
        r"\b(dato\w*\s+(incorrecto\w*|mal\w*)|no\s+coincide|"
        r"desactualizad\w*)\b", re.IGNORECASE)),
    (TipoIncidente.PROBLEMA_RENDIMIENTO, re.compile(
        r"\b(lent\w*|demora\w*|timeout|tarda\s+mucho)\b", re.IGNORECASE)),
    (TipoIncidente.RECLAMO_CONTRACTUAL, re.compile(
        r"\b(contrato|sla|incumplimiento)\b", re.IGNORECASE)),
    (TipoIncidente.INCIDENTE_SEGURIDAD, re.compile(
        r"\b(acceso\s+no\s+autorizado|vulnerabilidad|fuga\s+de\s+datos)\b",
        re.IGNORECASE)),
    (TipoIncidente.SOLICITUD_CAMBIO, re.compile(
        r"\b(podr[ií]an\s+agregar|solicito\s+(un\s+)?cambio|"
        r"nos\s+gustar[ií]a\s+que)\b", re.IGNORECASE)),
    (TipoIncidente.ERROR_FUNCIONAL, re.compile(
        r"\b(error|falla|bug|no\s+funciona)\b", re.IGNORECASE)),
]

_REINCIDENCIA = re.compile(
    r"\b(otra\s+vez|de\s+nuevo|tercera\s+vez|ya\s+report[eé]|"
    r"nuevamente|reincidente)\b", re.IGNORECASE)

_RIESGO_CONTRACTUAL = re.compile(
    r"\b(contrato|acci[oó]n\s+legal|demanda|cancelar\s+el\s+servicio|sla)\b",
    re.IGNORECASE)


def _primero_que_matchea(texto, tabla, default):
    for etiqueta, patron in tabla:
        if patron.search(texto):
            return etiqueta
    return default


def clasificar_por_reglas(req: AnalisisRequest) -> SalidaLLM:
    """Triaje por coincidencia lexica. Sin red, sin costo, determinista:
    corre en CI en cada push como regresion (ver .github/workflows/ci.yml)."""
    texto = f"{req.asunto} {req.descripcion}"

    animo = _primero_que_matchea(texto, _LEXICO_ANIMO, Animo.NEUTRAL)
    impacto = _primero_que_matchea(texto, _LEXICO_IMPACTO, Impacto.I0_NULO)
    tipo = _primero_que_matchea(texto, _LEXICO_TIPO, TipoIncidente.CONSULTA_INFORMACION)

    return SalidaLLM(
        animo=AnimoClasificado(valor=animo, confianza=_CONFIANZA_FALLBACK,
                                evidencia="clasificado por reglas (sin LLM disponible)"),
        impacto=ImpactoClasificado(valor=impacto, confianza=_CONFIANZA_FALLBACK,
                                    evidencia="clasificado por reglas (sin LLM disponible)"),
        tipo_incidente=TipoClasificado(valor=tipo, confianza=_CONFIANZA_FALLBACK,
                                        evidencia="clasificado por reglas (sin LLM disponible)"),
        reincidencia_declarada=bool(_REINCIDENCIA.search(texto)),
        riesgo_contractual=bool(_RIESGO_CONTRACTUAL.search(texto)),
        resumen_ejecutivo=f"[Fallback sin LLM] {req.asunto}".strip(),
        respuesta_sugerida=(
            "Gracias por contactarnos. Tu ticket fue registrado y sera "
            "revisado por un analista a la brevedad."
        ),
        intento_manipulacion=False,
    )
