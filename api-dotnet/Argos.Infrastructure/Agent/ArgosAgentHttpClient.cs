using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Argos.Application.Ports;
using Argos.Domain.Entities;
using Argos.Domain.Enums;

namespace Argos.Infrastructure.Agent;

// DTOs privados del adaptador: reflejan el JSON tal como lo serializa
// Pydantic en agent/argos/schemas.py (snake_case). Nunca se filtran
// fuera de este archivo; el puerto (IAgentClient) solo habla en
// terminos del dominio (TicketAnalysis).

internal sealed record AnalisisRequestDto(
    [property: JsonPropertyName("ticket_id")] string TicketId,
    [property: JsonPropertyName("asunto")] string Asunto,
    [property: JsonPropertyName("descripcion")] string Descripcion,
    [property: JsonPropertyName("tickets_previos_cliente")] int TicketsPreviosCliente);

internal sealed record AnalisisResponseDto(
    [property: JsonPropertyName("animo")] int Animo,
    [property: JsonPropertyName("animo_confianza")] decimal AnimoConfianza,
    [property: JsonPropertyName("animo_evidencia")] string AnimoEvidencia,
    [property: JsonPropertyName("impacto")] int Impacto,
    [property: JsonPropertyName("impacto_confianza")] decimal ImpactoConfianza,
    [property: JsonPropertyName("impacto_evidencia")] string ImpactoEvidencia,
    [property: JsonPropertyName("tipo_incidente")] string TipoIncidente,
    [property: JsonPropertyName("tipo_evidencia")] string TipoEvidencia,
    [property: JsonPropertyName("reincidencia")] bool Reincidencia,
    [property: JsonPropertyName("riesgo_contractual")] bool RiesgoContractual,
    [property: JsonPropertyName("prioridad_sugerida")] int PrioridadSugerida,
    [property: JsonPropertyName("prioridad_regla")] string PrioridadRegla,
    [property: JsonPropertyName("requiere_revision")] bool RequiereRevision,
    [property: JsonPropertyName("notificar_lider")] bool NotificarLider,
    [property: JsonPropertyName("resumen_ejecutivo")] string ResumenEjecutivo,
    [property: JsonPropertyName("respuesta_sugerida")] string RespuestaSugerida,
    [property: JsonPropertyName("confianza_min")] decimal ConfianzaMin,
    [property: JsonPropertyName("origen")] string Origen,
    [property: JsonPropertyName("prompt_version")] string PromptVersion,
    [property: JsonPropertyName("latencia_ms")] double? LatenciaMs,
    [property: JsonPropertyName("tokens_in")] int? TokensIn,
    [property: JsonPropertyName("tokens_out")] int? TokensOut);

/// <summary>
/// Adaptador de IAgentClient hacia argos-agent (FastAPI). El HttpClient
/// que se inyecta ya trae las politicas de resiliencia (retry, circuit
/// breaker, timeout) aplicadas en Program.cs via ResiliencePolicies.
/// </summary>
public sealed class ArgosAgentHttpClient(HttpClient http) : IAgentClient
{
    public async Task<TicketAnalysis> AnalizarAsync(
        Guid ticketId, string asunto, string descripcion,
        int ticketsPreviosCliente, CancellationToken ct = default)
    {
        var payload = new AnalisisRequestDto(
            ticketId.ToString(), asunto, descripcion, ticketsPreviosCliente);

        using var respuesta = await http.PostAsJsonAsync(
            "/analyze", payload,
            options: null,
            cancellationToken: ct);
        respuesta.EnsureSuccessStatusCode();

        var dto = await respuesta.Content.ReadFromJsonAsync<AnalisisResponseDto>(
            cancellationToken: ct)
            ?? throw new InvalidOperationException("El agente devolvio una respuesta vacia.");

        return new TicketAnalysis
        {
            EstadoAnimo = (Animo)dto.Animo,
            AnimoNivel = dto.Animo,
            AnimoConfianza = dto.AnimoConfianza,
            AnimoEvidencia = dto.AnimoEvidencia,
            Impacto = (Impacto)dto.Impacto,
            ImpactoConfianza = dto.ImpactoConfianza,
            ImpactoEvidencia = dto.ImpactoEvidencia,
            TipoIncidente = dto.TipoIncidente,
            TipoEvidencia = dto.TipoEvidencia,
            PrioridadSugerida = (Prioridad)dto.PrioridadSugerida,
            PrioridadRegla = dto.PrioridadRegla,
            ReincidenciaDeclarada = dto.Reincidencia,
            RiesgoContractual = dto.RiesgoContractual,
            RequiereRevision = dto.RequiereRevision,
            NotificarLider = dto.NotificarLider,
            ResumenEjecutivo = dto.ResumenEjecutivo,
            RespuestaSugerida = dto.RespuestaSugerida,
            ConfianzaMin = dto.ConfianzaMin,
            Origen = dto.Origen,
            PromptVersion = dto.PromptVersion,
            LatenciaMs = dto.LatenciaMs,
            TokensIn = dto.TokensIn,
            TokensOut = dto.TokensOut,
        };
    }
}
