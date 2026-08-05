namespace Argos.Domain.Enums;

public enum EstadoTicket
{
    Abierto,
    EnAnalisis,
    Resuelto,
    Cerrado,
}

/// <summary>Escala ordinal 0-5. Debe reflejar exactamente los 6 niveles
/// de agent/argos/taxonomy.py (Animo). Ver ADR-0004.</summary>
public enum Animo
{
    Satisfecho = 0,
    Neutral = 1,
    Preocupado = 2,
    Molesto = 3,
    Frustrado = 4,
    Critico = 5,
}

/// <summary>Eje independiente del animo: gravedad operativa percibida.</summary>
public enum Impacto
{
    I0Nulo = 0,
    I1Bajo = 1,
    I2Medio = 2,
    I3Alto = 3,
}

/// <summary>P1 = mas urgente. La calcula el agente (matriz determinista),
/// nunca el LLM. Ver ADR-0003.</summary>
public enum Prioridad
{
    P1 = 1,
    P2 = 2,
    P3 = 3,
    P4 = 4,
}
