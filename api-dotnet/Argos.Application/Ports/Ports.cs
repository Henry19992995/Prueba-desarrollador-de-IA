using Argos.Domain.Entities;

namespace Argos.Application.Ports;

// Los puertos se DEFINEN aqui, en el nucleo, y se IMPLEMENTAN afuera en
// Argos.Infrastructure. Esa inversion es toda la arquitectura hexagonal:
// el nucleo declara lo que necesita, el mundo exterior se adapta.
//
// Prueba de que esta bien hecho: los tests de Argos.Tests no referencian
// Argos.Infrastructure. Si algun dia lo necesitan, algo se filtro.

public interface ITicketRepository
{
    Task<Ticket?> ObtenerAsync(Guid id, CancellationToken ct = default);
    Task<Ticket?> ObtenerPorNumeroAsync(string numero, CancellationToken ct = default);
    Task<IReadOnlyList<Ticket>> ListarAsync(int skip, int take, CancellationToken ct = default);

    /// <summary>
    /// Conteo objetivo de tickets del cliente en una ventana. Es la fuente
    /// de reincidencia que el redactor del ticket NO puede manipular,
    /// a diferencia de lo que declare en el texto.
    /// </summary>
    Task<int> ContarPorClienteAsync(string email, int dias, CancellationToken ct = default);

    Task<string> SiguienteNumeroAsync(CancellationToken ct = default);
    Task AgregarAsync(Ticket ticket, CancellationToken ct = default);
    Task GuardarAsync(CancellationToken ct = default);
}

/// <summary>Puerto hacia argos-agent. El nucleo no sabe que del otro lado hay un LLM.</summary>
public interface IAgentClient
{
    Task<TicketAnalysis> AnalizarAsync(
        Guid ticketId, string asunto, string descripcion,
        int ticketsPreviosCliente, CancellationToken ct = default);
}

/// <summary>Puerto de encolado. El adaptador es Redis, pero podria ser cualquier cosa.</summary>
public interface IAnalysisQueue
{
    Task EncolarAsync(Guid ticketId, CancellationToken ct = default);
    Task<Guid?> DesencolarAsync(TimeSpan espera, CancellationToken ct = default);
}
