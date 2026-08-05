using Microsoft.Extensions.Logging;
using Polly;
using Polly.Extensions.Http;
using Polly.Timeout;

namespace Argos.Infrastructure.Agent;

/// <summary>
/// Politicas de resiliencia para el HttpClient hacia argos-agent. El
/// agente puede estar arrancando en frio o momentaneamente degradado;
/// estas politicas evitan que un fallo transitorio ahi tumbe el
/// registro del ticket, que ya le respondio al usuario antes de
/// encolar el analisis (ver RegisterTicketHandler en TicketUseCases.cs).
/// </summary>
public static class ResiliencePolicies
{
    public static IAsyncPolicy<HttpResponseMessage> Retry(ILogger logger) =>
        HttpPolicyExtensions
            .HandleTransientHttpError()
            .Or<TimeoutRejectedException>()
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: intento => TimeSpan.FromMilliseconds(200 * Math.Pow(2, intento)),
                onRetry: (resultado, espera, intento, _) =>
                    logger.LogWarning(
                        "Reintento {Intento} hacia el agente tras {EsperaMs}ms: {Motivo}",
                        intento, espera.TotalMilliseconds,
                        resultado.Exception?.Message ?? resultado.Result?.StatusCode.ToString()));

    public static IAsyncPolicy<HttpResponseMessage> CircuitBreaker(ILogger logger) =>
        HttpPolicyExtensions
            .HandleTransientHttpError()
            .Or<TimeoutRejectedException>()
            .CircuitBreakerAsync(
                handledEventsAllowedBeforeBreaking: 5,
                durationOfBreak: TimeSpan.FromSeconds(30),
                onBreak: (resultado, duracion) =>
                    logger.LogError(
                        "Circuito abierto hacia el agente por {DuracionS}s: {Motivo}",
                        duracion.TotalSeconds,
                        resultado.Exception?.Message ?? resultado.Result?.StatusCode.ToString()),
                onReset: () => logger.LogInformation("Circuito hacia el agente cerrado de nuevo."));

    // Por intento. Dimensionado para el proveedor local (qwen2.5:14b:
    // p95 ~21s mas la carga en frio del modelo); con Anthropic sobra.
    // Puede ser generoso porque quien llama es el worker de fondo
    // (ADR-0002): ningun request de usuario espera este tiempo.
    public static IAsyncPolicy<HttpResponseMessage> Timeout() =>
        Policy.TimeoutAsync<HttpResponseMessage>(TimeSpan.FromSeconds(75));
}
