using Argos.Application.Ports;
using Argos.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Argos.Application.UseCases;

public static class AppConstants
{
    /// <summary>
    /// Debe coincidir con PROMPT_VERSION en agent/argos/schemas.py.
    /// El CI verifica la coincidencia: si divergen, los analisis quedan
    /// etiquetados con una version que no corresponde al prompt real y
    /// toda la comparativa historica se corrompe en silencio.
    /// </summary>
    public const string PromptVersion = "v1.2.0";
}

// ─────────────────────────────────────────────────────────────────────
// Registrar
// ─────────────────────────────────────────────────────────────────────

public sealed record RegisterTicketCommand(
    string ClienteNombre, string ClienteEmail, string Empresa,
    string Asunto, string Descripcion);

public sealed record RegisterTicketResult(Guid Id, string Numero);

public sealed class RegisterTicketHandler(
    ITicketRepository repo,
    IAnalysisQueue cola,
    ILogger<RegisterTicketHandler> log)
{
    public async Task<RegisterTicketResult> HandleAsync(
        RegisterTicketCommand cmd, CancellationToken ct = default)
    {
        var numero = await repo.SiguienteNumeroAsync(ct);
        var ticket = Ticket.Registrar(
            numero, cmd.ClienteNombre, cmd.ClienteEmail,
            cmd.Empresa, cmd.Asunto, cmd.Descripcion);

        await repo.AgregarAsync(ticket, ct);
        await repo.GuardarAsync(ct);

        // Se responde al usuario SIN esperar al agente. Si el LLM esta
        // caido, el ticket igual existe. El analisis es enriquecimiento,
        // nunca un prerrequisito del registro.
        await cola.EncolarAsync(ticket.Id, ct);

        log.LogInformation("Ticket {Numero} registrado y encolado.", numero);
        return new RegisterTicketResult(ticket.Id, ticket.Numero);
    }
}

// ─────────────────────────────────────────────────────────────────────
// Analizar
// ─────────────────────────────────────────────────────────────────────

public sealed record AnalyzeTicketCommand(Guid TicketId);

public sealed class AnalyzeTicketHandler(
    ITicketRepository repo,
    IAgentClient agente,
    ILogger<AnalyzeTicketHandler> log)
{
    public async Task HandleAsync(AnalyzeTicketCommand cmd, CancellationToken ct = default)
    {
        var ticket = await repo.ObtenerAsync(cmd.TicketId, ct)
            ?? throw new DomainException($"Ticket {cmd.TicketId} no existe.");

        if (ticket.YaAnalizadoCon(AppConstants.PromptVersion))
        {
            log.LogInformation("Ticket {Num} ya analizado con {V}; se omite.",
                               ticket.Numero, AppConstants.PromptVersion);
            return;
        }

        ticket.IniciarAnalisis();
        await repo.GuardarAsync(ct);

        var previos = await repo.ContarPorClienteAsync(ticket.ClienteEmail, 90, ct);

        var analisis = await agente.AnalizarAsync(
            ticket.Id, ticket.Asunto, ticket.Descripcion, previos, ct);

        ticket.AdjuntarAnalisis(analisis);
        await repo.GuardarAsync(ct);

        log.LogInformation(
            "Ticket {Num} triado | animo={Animo} impacto={Imp} prioridad={P} " +
            "regla={Regla} origen={Origen} revision={Rev} conf={Conf:F2}",
            ticket.Numero, analisis.EstadoAnimo, analisis.Impacto,
            analisis.PrioridadSugerida, analisis.PrioridadRegla,
            analisis.Origen, analisis.RequiereRevision, analisis.ConfianzaMin);
    }
}
