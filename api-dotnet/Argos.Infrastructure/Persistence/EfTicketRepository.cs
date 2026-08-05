using System.Data;
using Argos.Application.Ports;
using Argos.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Argos.Infrastructure.Persistence;

public sealed class EfTicketRepository(ArgosDbContext db) : ITicketRepository
{
    public Task<Ticket?> ObtenerAsync(Guid id, CancellationToken ct = default) =>
        db.Tickets.Include(t => t.Analisis).FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<Ticket?> ObtenerPorNumeroAsync(string numero, CancellationToken ct = default) =>
        db.Tickets.Include(t => t.Analisis).FirstOrDefaultAsync(t => t.Numero == numero, ct);

    public async Task<IReadOnlyList<Ticket>> ListarAsync(int skip, int take, CancellationToken ct = default) =>
        await db.Tickets
            .Include(t => t.Analisis)
            .OrderByDescending(t => t.CreadoEn)
            .Skip(skip).Take(take)
            .ToListAsync(ct);

    public Task<int> ContarPorClienteAsync(string email, int dias, CancellationToken ct = default)
    {
        var desde = DateTimeOffset.UtcNow.AddDays(-dias);
        return db.Tickets.CountAsync(t => t.ClienteEmail == email && t.CreadoEn >= desde, ct);
    }

    /// <summary>
    /// Usa una secuencia de Postgres (ticket_numero_seq, creada al
    /// arranque en Program.cs) en vez de contar filas: bajo concurrencia,
    /// contar y sumar uno produce numeros duplicados; nextval() no.
    /// </summary>
    public async Task<string> SiguienteNumeroAsync(CancellationToken ct = default)
    {
        var conexion = db.Database.GetDbConnection();
        if (conexion.State != ConnectionState.Open)
            await conexion.OpenAsync(ct);

        await using var comando = conexion.CreateCommand();
        comando.CommandText = "SELECT nextval('ticket_numero_seq')";
        var valor = (long)(await comando.ExecuteScalarAsync(ct))!;

        return $"TCK-{DateTimeOffset.UtcNow:yyyy}-{valor:D6}";
    }

    public async Task AgregarAsync(Ticket ticket, CancellationToken ct = default) =>
        await db.Tickets.AddAsync(ticket, ct);

    public Task GuardarAsync(CancellationToken ct = default) =>
        db.SaveChangesAsync(ct);
}
