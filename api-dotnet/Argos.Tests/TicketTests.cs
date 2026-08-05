using Argos.Application.Ports;
using Argos.Application.UseCases;
using Argos.Domain.Entities;
using Argos.Domain.Enums;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Argos.Tests;

// Prueba de que la arquitectura esta bien hecha: este archivo NO
// referencia Argos.Infrastructure. No hay base de datos, no hay HTTP,
// no hay Redis. Si algun dia hiciera falta, algo se filtro al nucleo.

public class TicketTests
{
    private static Ticket Crear() => Ticket.Registrar(
        "TCK-2026-000001", "Ana Torres", "ana@empresa.com",
        "Empresa SA", "El portal no carga", "Desde las 8am nadie puede ingresar.");

    [Fact]
    public void Registrar_dejaElTicketAbierto()
    {
        var t = Crear();
        t.Estado.Should().Be(EstadoTicket.Abierto);
        t.ClienteEmail.Should().Be("ana@empresa.com");
        t.AnalisisVigente.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Registrar_sinAsunto_falla(string asunto)
    {
        var act = () => Ticket.Registrar("TCK-1", "Ana", "a@b.com", "E", asunto, "desc");
        act.Should().Throw<DomainException>().WithMessage("*asunto*");
    }

    [Fact]
    public void Registrar_conCorreoInvalido_falla()
    {
        var act = () => Ticket.Registrar("TCK-1", "Ana", "sin-arroba", "E", "a", "d");
        act.Should().Throw<DomainException>().WithMessage("*Correo*");
    }

    [Fact]
    public void UnTicketCerrado_noAdmiteTransiciones()
    {
        var t = Crear();
        t.CambiarEstado(EstadoTicket.Cerrado);

        var act = () => t.CambiarEstado(EstadoTicket.Abierto);
        act.Should().Throw<DomainException>().WithMessage("*Transicion invalida*");
    }

    [Fact]
    public void AdjuntarAnalisis_versionaYnoSobreescribe()
    {
        var t = Crear();
        t.IniciarAnalisis();
        t.AdjuntarAnalisis(Analisis("v1.0.0", Prioridad.P3));
        t.AdjuntarAnalisis(Analisis("v1.2.0", Prioridad.P1));

        t.Analisis.Should().HaveCount(2);
        t.AnalisisVigente!.Version.Should().Be(2);
        t.AnalisisVigente.PrioridadSugerida.Should().Be(Prioridad.P1);
        // El historico sigue ahi: es la trazabilidad de la decision.
        t.Analisis.Single(a => a.Version == 1).PrioridadSugerida
            .Should().Be(Prioridad.P3);
    }

    [Fact]
    public void AdjuntarAnalisis_devuelveElTicketAbierto()
    {
        var t = Crear();
        t.IniciarAnalisis();
        t.Estado.Should().Be(EstadoTicket.EnAnalisis);

        t.AdjuntarAnalisis(Analisis("v1.2.0", Prioridad.P2));

        // El analisis enriquece; no resuelve.
        t.Estado.Should().Be(EstadoTicket.Abierto);
    }

    [Fact]
    public void YaAnalizadoCon_detectaLaVersionVigente()
    {
        var t = Crear();
        t.AdjuntarAnalisis(Analisis("v1.2.0", Prioridad.P4));

        t.YaAnalizadoCon("v1.2.0").Should().BeTrue();
        t.YaAnalizadoCon("v1.3.0").Should().BeFalse();
    }

    private static TicketAnalysis Analisis(string version, Prioridad p) => new()
    {
        EstadoAnimo = Animo.Neutral,
        AnimoNivel = 1,
        AnimoConfianza = 0.9m,
        Impacto = Impacto.I2Medio,
        TipoIncidente = "INDISPONIBILIDAD",
        PrioridadSugerida = p,
        PrioridadRegla = "MATRIZ[NEUTRAL][I2_MEDIO]",
        ResumenEjecutivo = "resumen",
        RespuestaSugerida = "respuesta",
        ConfianzaMin = 0.9m,
        PromptVersion = version
    };
}

public class AnalyzeTicketHandlerTests
{
    [Fact]
    public async Task NoVuelveALlamarAlAgente_siYaHayAnalisisDeLaMismaVersion()
    {
        var ticket = Ticket.Registrar(
            "TCK-1", "Ana", "a@b.com", "E", "asunto", "descripcion");
        ticket.AdjuntarAnalisis(new TicketAnalysis
        {
            TipoIncidente = "CONSULTA_INFORMACION",
            PrioridadRegla = "MATRIZ",
            ResumenEjecutivo = "r",
            RespuestaSugerida = "r",
            PromptVersion = AppConstants.PromptVersion
        });

        var repo = Substitute.For<ITicketRepository>();
        repo.ObtenerAsync(ticket.Id, Arg.Any<CancellationToken>()).Returns(ticket);
        var agente = Substitute.For<IAgentClient>();

        var handler = new AnalyzeTicketHandler(
            repo, agente, NullLogger<AnalyzeTicketHandler>.Instance);

        await handler.HandleAsync(new AnalyzeTicketCommand(ticket.Id));

        // Idempotencia: cero llamados al LLM, cero costo.
        await agente.DidNotReceiveWithAnyArgs().AnalizarAsync(
            default, default!, default!, default);
    }

    [Fact]
    public async Task PasaElConteoObjetivoDeTicketsPrevios_alAgente()
    {
        var ticket = Ticket.Registrar(
            "TCK-2", "Ana", "a@b.com", "E", "asunto", "descripcion");

        var repo = Substitute.For<ITicketRepository>();
        repo.ObtenerAsync(ticket.Id, Arg.Any<CancellationToken>()).Returns(ticket);
        repo.ContarPorClienteAsync("a@b.com", 90, Arg.Any<CancellationToken>())
            .Returns(4);

        var agente = Substitute.For<IAgentClient>();
        agente.AnalizarAsync(
                Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new TicketAnalysis
            {
                TipoIncidente = "ERROR_FUNCIONAL",
                PrioridadRegla = "MATRIZ",
                ResumenEjecutivo = "r",
                RespuestaSugerida = "r",
                PromptVersion = AppConstants.PromptVersion
            });

        var handler = new AnalyzeTicketHandler(
            repo, agente, NullLogger<AnalyzeTicketHandler>.Instance);

        await handler.HandleAsync(new AnalyzeTicketCommand(ticket.Id));

        // La reincidencia objetiva no la puede manipular quien escribe el ticket.
        await agente.Received(1).AnalizarAsync(
            ticket.Id, Arg.Any<string>(), Arg.Any<string>(), 4,
            Arg.Any<CancellationToken>());
    }
}
