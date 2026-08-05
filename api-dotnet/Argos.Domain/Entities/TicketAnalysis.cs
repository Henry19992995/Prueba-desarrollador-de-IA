using Argos.Domain.Enums;

namespace Argos.Domain.Entities;

/// <summary>
/// Resultado de un analisis de IA sobre un ticket. Solo se crea a traves
/// de <see cref="Ticket.AdjuntarAnalisis"/>, que le asigna la version de
/// forma centralizada mediante <see cref="AsignarVersion"/>: nunca se
/// construye "vigente" desde afuera del agregado.
///
/// Es append-only: cada nuevo analisis es una fila nueva, nunca una
/// actualizacion. Eso es lo que permite comparar el desempeno de dos
/// versiones de prompt sobre el mismo ticket (ver README, seccion
/// "Verificaciones automaticas del CI").
/// </summary>
public sealed class TicketAnalysis
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid TicketId { get; private set; }
    public int Version { get; private set; }

    public Animo EstadoAnimo { get; init; }
    public int AnimoNivel { get; init; }
    public decimal AnimoConfianza { get; init; }
    public string AnimoEvidencia { get; init; } = "";

    public Impacto Impacto { get; init; }
    public decimal ImpactoConfianza { get; init; }
    public string ImpactoEvidencia { get; init; } = "";

    /// <summary>Coincide con TipoIncidente del agente (string, ver
    /// agent/argos/taxonomy.py). No es un enum en .NET a proposito: el
    /// tipo de incidente es de enrutamiento, no de urgencia, y el
    /// agente es la unica fuente de verdad de sus categorias.</summary>
    public string TipoIncidente { get; init; } = "";
    public string TipoEvidencia { get; init; } = "";

    public Prioridad PrioridadSugerida { get; init; }
    public string PrioridadRegla { get; init; } = "";

    public bool ReincidenciaDeclarada { get; init; }
    public bool RiesgoContractual { get; init; }
    public bool RequiereRevision { get; init; }
    public bool NotificarLider { get; init; }

    public string ResumenEjecutivo { get; init; } = "";
    public string RespuestaSugerida { get; init; } = "";

    public decimal ConfianzaMin { get; init; }

    /// <summary>"LLM" o "FALLBACK". Ver OV-5 en taxonomy.py: un analisis
    /// con Origen=FALLBACK nunca llega a P1 sin revision humana.</summary>
    public string Origen { get; init; } = "LLM";

    /// <summary>Debe coincidir con AppConstants.PromptVersion. Verificado
    /// por el job `contrato` del CI.</summary>
    public string PromptVersion { get; init; } = "";

    public double? LatenciaMs { get; init; }
    public int? TokensIn { get; init; }
    public int? TokensOut { get; init; }

    public DateTimeOffset CreadoEn { get; private set; } = DateTimeOffset.UtcNow;

    /// <summary>Solo la invoca Ticket.AdjuntarAnalisis. La version es
    /// responsabilidad del agregado, no del analisis en si.</summary>
    internal void AsignarVersion(Guid ticketId, int version)
    {
        TicketId = ticketId;
        Version = version;
    }
}
