using Argos.Application.Ports;
using StackExchange.Redis;

namespace Argos.Infrastructure.Queue;

/// <summary>Adaptador de IAnalysisQueue. El puerto no sabe que del otro
/// lado hay Redis: podria ser cualquier cosa (ver Ports.cs).</summary>
public sealed class RedisAnalysisQueue(IConnectionMultiplexer redis) : IAnalysisQueue
{
    private const string Clave = "argos:cola:analisis";

    public async Task EncolarAsync(Guid ticketId, CancellationToken ct = default)
    {
        var db = redis.GetDatabase();
        await db.ListLeftPushAsync(Clave, ticketId.ToString());
    }

    /// <summary>
    /// StackExchange.Redis no expone BLPOP de forma async nativa; se
    /// emula con un poll corto acotado por `espera`. Para el volumen de
    /// este sistema (triaje, no un stream de alto throughput) el costo
    /// de esta simplificacion es aceptable; si creciera, el reemplazo
    /// natural es Redis Streams (XREAD BLOCK).
    /// </summary>
    public async Task<Guid?> DesencolarAsync(TimeSpan espera, CancellationToken ct = default)
    {
        var db = redis.GetDatabase();
        var limite = DateTimeOffset.UtcNow + espera;

        while (DateTimeOffset.UtcNow < limite && !ct.IsCancellationRequested)
        {
            var valor = await db.ListRightPopAsync(Clave);
            if (valor.HasValue && Guid.TryParse(valor.ToString(), out var id))
                return id;

            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(200), ct);
            }
            catch (TaskCanceledException)
            {
                return null;
            }
        }

        return null;
    }
}
