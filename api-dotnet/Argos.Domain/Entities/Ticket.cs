using Argos.Domain.Enums;

namespace Argos.Domain.Entities;

public sealed class DomainException(string mensaje) : Exception(mensaje);

/// <summary>
/// Raiz de agregado. Un ticket es la unidad de consistencia: sus analisis
/// solo se crean y se leen a traves de el, nunca por separado.
/// </summary>
public sealed class Ticket
{
    private readonly List<TicketAnalysis> _analisis = [];

    public Guid Id { get; private set; }
    public string Numero { get; private set; } = default!;
    public string ClienteNombre { get; private set; } = default!;
    public string ClienteEmail { get; private set; } = default!;
    public string Empresa { get; private set; } = default!;
    public string Asunto { get; private set; } = default!;
    public string Descripcion { get; private set; } = default!;
    public EstadoTicket Estado { get; private set; }
    public DateTimeOffset CreadoEn { get; private set; }
    public DateTimeOffset ActualizadoEn { get; private set; }

    public IReadOnlyList<TicketAnalysis> Analisis => _analisis.AsReadOnly();

    /// <summary>
    /// El analisis vigente es el de mayor version. Los anteriores no se
    /// borran nunca: son la trazabilidad de por que se priorizo de cierta
    /// forma en una fecha dada, y la unica manera de comparar el
    /// desempeno de dos versiones de prompt sobre trafico real.
    /// </summary>
    public TicketAnalysis? AnalisisVigente =>
        _analisis.MaxBy(a => a.Version);

    private Ticket() { }   // EF Core

    public static Ticket Registrar(
        string numero, string clienteNombre, string clienteEmail,
        string empresa, string asunto, string descripcion)
    {
        if (string.IsNullOrWhiteSpace(numero))
            throw new DomainException("El numero de ticket es obligatorio.");
        if (string.IsNullOrWhiteSpace(asunto))
            throw new DomainException("El asunto es obligatorio.");
        if (asunto.Length > 240)
            throw new DomainException("El asunto excede 240 caracteres.");
        if (string.IsNullOrWhiteSpace(descripcion))
            throw new DomainException("La descripcion es obligatoria.");
        if (descripcion.Length > 8000)
            throw new DomainException("La descripcion excede 8000 caracteres.");
        if (!clienteEmail.Contains('@') || clienteEmail.Length > 160)
            throw new DomainException("Correo electronico invalido.");
        if (string.IsNullOrWhiteSpace(empresa))
            throw new DomainException("La empresa es obligatoria.");

        var ahora = DateTimeOffset.UtcNow;
        return new Ticket
        {
            Id = Guid.NewGuid(),
            Numero = numero,
            ClienteNombre = clienteNombre.Trim(),
            ClienteEmail = clienteEmail.Trim().ToLowerInvariant(),
            Empresa = empresa.Trim(),
            Asunto = asunto.Trim(),
            Descripcion = descripcion.Trim(),
            Estado = EstadoTicket.Abierto,
            CreadoEn = ahora,
            ActualizadoEn = ahora
        };
    }

    // Maquina de estados explicita. Una transicion invalida falla en el
    // dominio, con un mensaje de negocio, no como violacion de un CHECK
    // constraint tres capas mas abajo.
    private static readonly Dictionary<EstadoTicket, EstadoTicket[]> Transiciones = new()
    {
        [EstadoTicket.Abierto] = [EstadoTicket.EnAnalisis, EstadoTicket.Resuelto, EstadoTicket.Cerrado],
        [EstadoTicket.EnAnalisis] = [EstadoTicket.Abierto, EstadoTicket.Resuelto, EstadoTicket.Cerrado],
        [EstadoTicket.Resuelto] = [EstadoTicket.Cerrado, EstadoTicket.Abierto],
        [EstadoTicket.Cerrado] = []
    };

    public void CambiarEstado(EstadoTicket nuevo)
    {
        if (nuevo == Estado) return;
        if (!Transiciones[Estado].Contains(nuevo))
            throw new DomainException($"Transicion invalida: {Estado} -> {nuevo}.");
        Estado = nuevo;
        ActualizadoEn = DateTimeOffset.UtcNow;
    }

    public void IniciarAnalisis() => CambiarEstado(EstadoTicket.EnAnalisis);

    public void AdjuntarAnalisis(TicketAnalysis analisis)
    {
        ArgumentNullException.ThrowIfNull(analisis);

        var version = (_analisis.Count == 0 ? 0 : _analisis.Max(a => a.Version)) + 1;
        analisis.AsignarVersion(Id, version);
        _analisis.Add(analisis);

        // El analisis ENRIQUECE, no resuelve. El ticket vuelve a Abierto
        // ya triado y entra a la cola priorizada del analista.
        if (Estado == EstadoTicket.EnAnalisis)
            CambiarEstado(EstadoTicket.Abierto);

        ActualizadoEn = DateTimeOffset.UtcNow;
    }

    /// <summary>Idempotencia: no se vuelve a pagar el LLM por la misma version de prompt.</summary>
    public bool YaAnalizadoCon(string promptVersion) =>
        AnalisisVigente?.PromptVersion == promptVersion;
}
