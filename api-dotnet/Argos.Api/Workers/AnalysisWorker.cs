using Argos.Application.Ports;
using Argos.Application.UseCases;

namespace Argos.Api.Workers;

/// <summary>
/// Consume la cola de analisis (Redis) y ejecuta AnalyzeTicketHandler
/// para cada ticket encolado. Corre fuera del ciclo request/response:
/// RegisterTicketHandler ya le respondio al cliente antes de que este
/// worker toque el ticket (ver TicketUseCases.cs) - si el agente esta
/// caido, el ticket igual existe.
/// </summary>
public sealed class AnalysisWorker(
    IServiceScopeFactory scopeFactory,
    IAnalysisQueue cola,
    ILogger<AnalysisWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        log.LogInformation("AnalysisWorker iniciado.");

        while (!stoppingToken.IsCancellationRequested)
        {
            Guid? ticketId;
            try
            {
                ticketId = await cola.DesencolarAsync(TimeSpan.FromSeconds(5), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (ticketId is null)
                continue;

            // AnalyzeTicketHandler y su repositorio son Scoped; este
            // worker es Singleton (AddHostedService). Se abre un scope
            // nuevo por ticket, como si fuera un request.
            using var scope = scopeFactory.CreateScope();
            var handler = scope.ServiceProvider.GetRequiredService<AnalyzeTicketHandler>();

            try
            {
                await handler.HandleAsync(new AnalyzeTicketCommand(ticketId.Value), stoppingToken);
            }
            catch (Exception ex)
            {
                // Un fallo aca no debe tumbar el worker: el ticket queda
                // en EnAnalisis y puede reintentarse. Preferible a
                // perder el proceso completo por un ticket problematico.
                log.LogError(ex, "Fallo analizando el ticket {TicketId}.", ticketId);
            }
        }

        log.LogInformation("AnalysisWorker detenido.");
    }
}
