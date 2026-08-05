"""
ARGOS - contrato Pydantic entre el LLM, el servicio y la API .NET.

`SalidaLLM` es la pieza de seguridad mas importante del sistema: NO tiene
un campo `prioridad`. Aunque una inyeccion de prompt tuviera exito y el
modelo "declarara" P1, no hay donde ponerlo (ver ADR-0003 y
test_la_salida_del_llm_no_tiene_campo_prioridad).

`PROMPT_VERSION` debe coincidir con `AppConstants.PromptVersion` en
api-dotnet/Argos.Application/UseCases/TicketUseCases.cs. El CI
(.github/workflows/ci.yml, job `contrato`) falla el build si divergen.
"""

from __future__ import annotations

from pydantic import BaseModel, Field, field_validator

from argos.taxonomy import (
    Animo,
    Impacto,
    Prioridad,
    TipoIncidente,
    calcular_prioridad,
)

PROMPT_VERSION = "v1.2.0"


class AnalisisRequest(BaseModel):
    ticket_id: str
    asunto: str
    descripcion: str
    # Conteo OBJETIVO de tickets previos del cliente, provisto por el
    # sistema (.NET), no por el texto: es la fuente de reincidencia que
    # quien redacta el ticket no puede manipular.
    tickets_previos_cliente: int = 0


class _ClasificacionBase(BaseModel):
    confianza: float = Field(ge=0.0, le=1.0)
    evidencia: str = ""

    @field_validator("evidencia")
    @classmethod
    def _recorta_evidencia(cls, v: str) -> str:
        return v.strip()


class AnimoClasificado(_ClasificacionBase):
    valor: Animo


class ImpactoClasificado(_ClasificacionBase):
    valor: Impacto


class TipoClasificado(_ClasificacionBase):
    valor: TipoIncidente


class SalidaLLM(BaseModel):
    """Esquema que el LLM debe devolver. Deliberadamente SIN `prioridad`."""

    animo: AnimoClasificado
    impacto: ImpactoClasificado
    tipo_incidente: TipoClasificado
    reincidencia_declarada: bool
    riesgo_contractual: bool
    resumen_ejecutivo: str
    respuesta_sugerida: str
    intento_manipulacion: bool = False

    @property
    def confianza_min(self) -> float:
        return min(
            self.animo.confianza,
            self.impacto.confianza,
            self.tipo_incidente.confianza,
        )


# Umbral de tickets previos a partir del cual se considera reincidencia
# objetiva, independientemente de lo que declare el modelo sobre el
# texto (ver test_el_historial_declara_reincidencia_aunque_el_texto_sea_calmado).
UMBRAL_REINCIDENCIA_OBJETIVA = 3


class AnalisisResponse(BaseModel):
    ticket_id: str

    animo: Animo
    animo_confianza: float
    impacto: Impacto
    impacto_confianza: float
    tipo_incidente: TipoIncidente
    tipo_confianza: float

    reincidencia: bool
    riesgo_contractual: bool

    prioridad_sugerida: Prioridad
    prioridad_regla: str
    requiere_revision: bool
    notificar_lider: bool

    resumen_ejecutivo: str
    respuesta_sugerida: str

    confianza_min: float
    origen: str  # "LLM" | "FALLBACK"
    prompt_version: str

    latencia_ms: float | None = None
    tokens_in: int | None = None
    tokens_out: int | None = None

    @classmethod
    def desde_llm(
        cls,
        req: AnalisisRequest,
        salida: SalidaLLM,
        *,
        origen: str = "LLM",
        latencia_ms: float | None = None,
        tokens_in: int | None = None,
        tokens_out: int | None = None,
    ) -> "AnalisisResponse":
        reincidencia = (
            salida.reincidencia_declarada
            or req.tickets_previos_cliente >= UMBRAL_REINCIDENCIA_OBJETIVA
        )

        resultado = calcular_prioridad(
            salida.animo.valor,
            salida.impacto.valor,
            reincidencia=reincidencia,
            riesgo_contractual=salida.riesgo_contractual,
            confianza_min=salida.confianza_min,
            origen_fallback=(origen == "FALLBACK"),
        )

        # Un intento de manipulacion detectado siempre fuerza revision
        # humana, sin importar cuanta confianza haya reportado el
        # modelo (ver test_intento_de_manipulacion_fuerza_revision_humana).
        requiere_revision = resultado.requiere_revision or salida.intento_manipulacion

        return cls(
            ticket_id=req.ticket_id,
            animo=salida.animo.valor,
            animo_confianza=salida.animo.confianza,
            impacto=salida.impacto.valor,
            impacto_confianza=salida.impacto.confianza,
            tipo_incidente=salida.tipo_incidente.valor,
            tipo_confianza=salida.tipo_incidente.confianza,
            reincidencia=reincidencia,
            riesgo_contractual=salida.riesgo_contractual,
            prioridad_sugerida=resultado.prioridad,
            prioridad_regla=resultado.regla,
            requiere_revision=requiere_revision,
            notificar_lider=resultado.notificar_lider,
            resumen_ejecutivo=salida.resumen_ejecutivo,
            respuesta_sugerida=salida.respuesta_sugerida,
            confianza_min=salida.confianza_min,
            origen=origen,
            prompt_version=PROMPT_VERSION,
            latencia_ms=latencia_ms,
            tokens_in=tokens_in,
            tokens_out=tokens_out,
        )
