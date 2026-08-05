using Microsoft.Extensions.Logging;
using Polly;
using Polly.Extensions.Http;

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
            .CircuitBreakerAsync(
                handledEventsAllowedBeforeBreaking: 5,
                durationOfBreak: TimeSpan.FromSeconds(30),
                onBreak: (resultado, duracion) =>
                    logger.LogError(
                        "Circuito abierto hacia el agente por {DuracionS}s: {Motivo}",
                        duracion.TotalSeconds,
                        resultado.Exception?.Message ?? resultado.Result?.StatusCode.ToString()),
                onReset: () => logger.LogInformation("Circuito hacia el agente cerrado de nuevo."));

    public static IAsyncPolicy<HttpResponseMessage> Timeout() =>
        Policy.TimeoutAsync<HttpResponseMessage>(TimeSpan.FromSeconds(10));
}
