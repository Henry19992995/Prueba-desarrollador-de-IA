using Argos.Application.Ports;
using Argos.Application.UseCases;
using Argos.Domain.Entities;

namespace Argos.Api.Endpoints;

public sealed record RegistrarTicketDto(
    string ClienteNombre, string ClienteEmail, string Empresa,
    string Asunto, string Descripcion);

public sealed record AnalisisDto(
    string EstadoAnimo, string AnimoEvidencia,
    string Impacto, string ImpactoEvidencia,
    string TipoIncidente, string TipoEvidencia,
    string PrioridadSugerida, string PrioridadRegla, bool RequiereRevision,
    bool NotificarLider, string ResumenEjecutivo, string RespuestaSugerida,
    decimal ConfianzaMin, string Origen, int Version)
{
    public static AnalisisDto Desde(TicketAnalysis a) => new(
        a.EstadoAnimo.ToString(), a.AnimoEvidencia,
        a.Impacto.ToString(), a.ImpactoEvidencia,
        a.TipoIncidente, a.TipoEvidencia,
        a.PrioridadSugerida.ToString(), a.PrioridadRegla, a.RequiereRevision,
        a.NotificarLider, a.ResumenEjecutivo, a.RespuestaSugerida,
        a.ConfianzaMin, a.Origen, a.Version);
}

public sealed record TicketDto(
    Guid Id, string Numero, string ClienteNombre, string ClienteEmail,
    string Empresa, string Asunto, string Descripcion, string Estado,
    DateTimeOffset CreadoEn, AnalisisDto? AnalisisVigente)
{
    public static TicketDto Desde(Ticket t) => new(
        t.Id, t.Numero, t.ClienteNombre, t.ClienteEmail, t.Empresa,
        t.Asunto, t.Descripcion, t.Estado.ToString(), t.CreadoEn,
        t.AnalisisVigente is { } a ? AnalisisDto.Desde(a) : null);
}

public static class TicketEndpoints
{
    public static void MapTicketEndpoints(this WebApplication app)
    {
        var grupo = app.MapGroup("/tickets").WithTags("Tickets");

        grupo.MapPost("/", async (
            RegistrarTicketDto dto, RegisterTicketHandler handler, CancellationToken ct) =>
        {
            var resultado = await handler.HandleAsync(
                new RegisterTicketCommand(
                    dto.ClienteNombre, dto.ClienteEmail, dto.Empresa,
                    dto.Asunto, dto.Descripcion),
                ct);
            return Results.Created($"/tickets/{resultado.Id}", resultado);
        });

        grupo.MapGet("/{id:guid}", async (
            Guid id, ITicketRepository repo, CancellationToken ct) =>
        {
            var ticket = await repo.ObtenerAsync(id, ct);
            return ticket is null ? Results.NotFound() : Results.Ok(TicketDto.Desde(ticket));
        });

        // Listado en cola priorizada: mas urgente primero. El
        // ordenamiento por prioridad (P1..P4) vive aca, no en el
        // agente ni en el dominio, porque es una preferencia de
        // presentacion, no una regla de negocio.
        grupo.MapGet("/", async (
            ITicketRepository repo, CancellationToken ct, int skip = 0, int take = 20) =>
        {
            var limite = Math.Clamp(take, 1, 100);
            var tickets = await repo.ListarAsync(skip, limite, ct);
            var ordenados = tickets
                .Select(TicketDto.Desde)
                .OrderBy(t => t.AnalisisVigente?.PrioridadSugerida ?? "P9")
                .ThenByDescending(t => t.CreadoEn);
            return Results.Ok(ordenados);
        });
    }
}
