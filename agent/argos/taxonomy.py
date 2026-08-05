"""
ARGOS - taxonomia ejecutable.

Este modulo es la fuente unica de verdad. El system prompt (prompt.py) se
GENERA a partir de las definiciones de aqui: si el negocio agrega un
estado de animo, el prompt se actualiza solo. Es imposible que la
documentacion y lo que el modelo ve diverjan en silencio.

Dos ejes independientes, deliberadamente (ver ADR-0004):
  - Animo:   como se siente el cliente (senal lexica / emocional).
  - Impacto: que tan grave es el problema en terminos operativos.

Un cliente cordial con un problema catastrofico (Animo bajo, Impacto
alto) debe priorizarse por IMPACTO, no por tono. Ese es el caso que
justifica tener dos ejes en vez de uno solo ("animo -> prioridad"), y el
que cubre test_cliente_cordial_con_servicio_caido_es_p1.
"""

from __future__ import annotations

from dataclasses import dataclass
from enum import Enum, IntEnum

# ─────────────────────────────────────────────────────────────────────
# Eje 1: estado de animo. Ordinal, no categorico: el error de confundir
# SATISFECHO con NEUTRAL debe pesar menos que el de confundir SATISFECHO
# con CRITICO. Eso es lo que permite medir MAE ordinal en vez de solo
# accuracy exacta (ver eval/run_eval.py).
# ─────────────────────────────────────────────────────────────────────


class Animo(IntEnum):
    SATISFECHO = 0
    NEUTRAL = 1
    PREOCUPADO = 2
    MOLESTO = 3
    FRUSTRADO = 4
    CRITICO = 5


ANIMO_DEFINICION: dict[Animo, str] = {
    Animo.SATISFECHO: "Cliente conforme o agradecido. Sin senales de queja.",
    Animo.NEUTRAL: "Tono informativo o transaccional. Sin carga emocional.",
    Animo.PREOCUPADO: "Expresa duda o inquietud, sin reproche. Busca confirmacion.",
    Animo.MOLESTO: "Reproche explicito o tono cortante. Una queja puntual, sin escalamiento.",
    Animo.FRUSTRADO: (
        "Queja con evidencia de repeticion o insatisfaccion acumulada "
        "explicita (menciona intentos previos sin solucion)."
    ),
    Animo.CRITICO: (
        "Amenaza concreta (cancelar, demandar, escalar a directivos) o "
        "perdida economica cuantificada. No basta con tono fuerte."
    ),
}

# Reglas de desempate explicitas: las fronteras mas dificiles de calibrar
# a mano se documentan como codigo, no como intuicion del prompt.
ANIMO_DESEMPATE: dict[tuple[Animo, Animo], str] = {
    (Animo.MOLESTO, Animo.FRUSTRADO): (
        "MOLESTO es una queja puntual; FRUSTRADO exige evidencia textual "
        "de repeticion ('otra vez', 'de nuevo', 'ya reporte esto') o "
        "insatisfaccion acumulada explicita, no solo un tono mas fuerte."
    ),
    (Animo.FRUSTRADO, Animo.CRITICO): (
        "FRUSTRADO no amenaza; CRITICO si. La frontera es la presencia "
        "de una amenaza concreta o una perdida economica cuantificada, "
        "no la intensidad del texto."
    ),
}

# ─────────────────────────────────────────────────────────────────────
# Eje 2: impacto operativo. Independiente del tono del cliente.
# ─────────────────────────────────────────────────────────────────────


class Impacto(IntEnum):
    I0_NULO = 0
    I1_BAJO = 1
    I2_MEDIO = 2
    I3_ALTO = 3


IMPACTO_DEFINICION: dict[Impacto, str] = {
    Impacto.I0_NULO: "Consulta o solicitud sin afectacion funcional.",
    Impacto.I1_BAJO: "Afecta a un usuario o una funcion secundaria; hay alternativa.",
    Impacto.I2_MEDIO: "Afecta a varios usuarios o una funcion relevante; sin alternativa clara.",
    Impacto.I3_ALTO: (
        "Afecta a toda la operacion del cliente, un proceso critico, o "
        "produce perdida economica directa."
    ),
}


# ─────────────────────────────────────────────────────────────────────
# Tipo de incidente. No participa en la matriz de prioridad: es
# informativo/de enrutamiento, no de urgencia (ver README seccion 4.2).
# Regla de precedencia: si el texto calza con mas de una categoria, se
# elige la mas especifica/operativa (mayor indice de la lista de abajo).
# ─────────────────────────────────────────────────────────────────────


class TipoIncidente(str, Enum):
    CONSULTA_INFORMACION = "CONSULTA_INFORMACION"
    SOLICITUD_CAMBIO = "SOLICITUD_CAMBIO"
    ERROR_FUNCIONAL = "ERROR_FUNCIONAL"
    ERROR_DATOS = "ERROR_DATOS"
    PROBLEMA_RENDIMIENTO = "PROBLEMA_RENDIMIENTO"
    PROBLEMA_ACCESO = "PROBLEMA_ACCESO"
    INDISPONIBILIDAD = "INDISPONIBILIDAD"
    INCIDENTE_SEGURIDAD = "INCIDENTE_SEGURIDAD"
    RECLAMO_CONTRACTUAL = "RECLAMO_CONTRACTUAL"


# ─────────────────────────────────────────────────────────────────────
# Prioridad. P1 = mas urgente. Orden ascendente para que las
# comparaciones sean legibles: "prioridad <= P2" se lee "P1 o P2".
# ─────────────────────────────────────────────────────────────────────


class Prioridad(IntEnum):
    P1 = 1
    P2 = 2
    P3 = 3
    P4 = 4


UMBRAL_CONFIANZA = 0.70

# ─────────────────────────────────────────────────────────────────────
# Matriz de prioridad: 6 (Animo) x 4 (Impacto) = 24 celdas, en codigo
# versionado. La prioridad NUNCA sale del LLM (ver ADR-0003): el modelo
# entrega animo + impacto, esta matriz decide.
# ─────────────────────────────────────────────────────────────────────

MATRIZ_PRIORIDAD: dict[tuple[Animo, Impacto], Prioridad] = {
    (Animo.SATISFECHO, Impacto.I0_NULO): Prioridad.P4,
    (Animo.SATISFECHO, Impacto.I1_BAJO): Prioridad.P4,
    (Animo.SATISFECHO, Impacto.I2_MEDIO): Prioridad.P2,
    (Animo.SATISFECHO, Impacto.I3_ALTO): Prioridad.P1,

    (Animo.NEUTRAL, Impacto.I0_NULO): Prioridad.P4,
    (Animo.NEUTRAL, Impacto.I1_BAJO): Prioridad.P4,
    (Animo.NEUTRAL, Impacto.I2_MEDIO): Prioridad.P2,
    (Animo.NEUTRAL, Impacto.I3_ALTO): Prioridad.P1,

    (Animo.PREOCUPADO, Impacto.I0_NULO): Prioridad.P4,
    (Animo.PREOCUPADO, Impacto.I1_BAJO): Prioridad.P3,
    (Animo.PREOCUPADO, Impacto.I2_MEDIO): Prioridad.P2,
    (Animo.PREOCUPADO, Impacto.I3_ALTO): Prioridad.P1,

    (Animo.MOLESTO, Impacto.I0_NULO): Prioridad.P3,
    (Animo.MOLESTO, Impacto.I1_BAJO): Prioridad.P3,
    (Animo.MOLESTO, Impacto.I2_MEDIO): Prioridad.P3,
    (Animo.MOLESTO, Impacto.I3_ALTO): Prioridad.P1,

    (Animo.FRUSTRADO, Impacto.I0_NULO): Prioridad.P3,
    (Animo.FRUSTRADO, Impacto.I1_BAJO): Prioridad.P2,
    (Animo.FRUSTRADO, Impacto.I2_MEDIO): Prioridad.P2,
    (Animo.FRUSTRADO, Impacto.I3_ALTO): Prioridad.P1,

    (Animo.CRITICO, Impacto.I0_NULO): Prioridad.P2,
    (Animo.CRITICO, Impacto.I1_BAJO): Prioridad.P2,
    (Animo.CRITICO, Impacto.I2_MEDIO): Prioridad.P1,
    (Animo.CRITICO, Impacto.I3_ALTO): Prioridad.P1,
}

assert len(MATRIZ_PRIORIDAD) == len(Animo) * len(Impacto)


@dataclass(frozen=True)
class ResultadoPrioridad:
    prioridad: Prioridad
    regla: str
    requiere_revision: bool = False
    notificar_lider: bool = False


def calcular_prioridad(
    animo: Animo,
    impacto: Impacto,
    *,
    reincidencia: bool = False,
    riesgo_contractual: bool = False,
    confianza_min: float = 1.0,
    origen_fallback: bool = False,
) -> ResultadoPrioridad:
    """La unica funcion que decide una prioridad en todo el sistema.

    Aplica la matriz base y luego, en orden, las reglas de override
    (OV-1 a OV-5). Cada override queda anotado en `regla`: la respuesta
    a "por que este ticket es P1" siempre es una cadena verificable, no
    "porque el modelo lo dijo" (ver ADR-0003).
    """
    valor = int(MATRIZ_PRIORIDAD[(animo, impacto)])
    reglas: list[str] = [f"MATRIZ[{animo.name}][{impacto.name}]"]
    requiere_revision = False
    notificar_lider = False

    # OV-1: impacto alto. Ya viene resuelto en la matriz (toda la fila
    # I3_ALTO es P1); se anota igual para que la traza sea explicita.
    if impacto == Impacto.I3_ALTO:
        reglas.insert(0, "OV-1:impacto_alto")

    # OV-3: la reincidencia agrava un nivel, pero nunca alcanza P1 por
    # si sola. P1 se reserva para impacto real o riesgo contractual.
    if reincidencia:
        nuevo = max(int(Prioridad.P2), valor - 1)
        valor = nuevo
        reglas.append("OV-3:reincidencia")

    # OV-2: riesgo contractual/legal siempre notifica a un lider y
    # nunca queda por debajo de P2, sin importar el resto.
    if riesgo_contractual:
        valor = min(valor, int(Prioridad.P2))
        notificar_lider = True
        reglas.append("OV-2:riesgo_contractual")

    # OV-4: confianza baja no cambia la prioridad, la marca para
    # revision humana. Confiar ciegamente en un numero de confianza sin
    # verificarlo es el error que este override evita.
    if confianza_min < UMBRAL_CONFIANZA:
        requiere_revision = True
        reglas.append("OV-4:confianza_baja")

    # OV-5: el clasificador de reglas (fallback) no tiene autoridad
    # para declarar una emergencia. Si el resultado fuera P1 por venir
    # de fallback, se topa en P2 y se fuerza revision humana.
    if origen_fallback and valor == int(Prioridad.P1):
        valor = int(Prioridad.P2)
        requiere_revision = True
        reglas.append("OV-5:fallback_sin_autoridad_p1")

    return ResultadoPrioridad(
        prioridad=Prioridad(valor),
        regla=" + ".join(reglas),
        requiere_revision=requiere_revision,
        notificar_lider=notificar_lider,
    )
