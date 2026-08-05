using Argos.Api.Endpoints;
using Argos.Api.Workers;
using Argos.Application.Ports;
using Argos.Application.UseCases;
using Argos.Domain.Entities;
using Argos.Infrastructure.Agent;
using Argos.Infrastructure.Persistence;
using Argos.Infrastructure.Queue;
using Microsoft.EntityFrameworkCore;
using Serilog;
using StackExchange.Redis;

// ─────────────────────────────────────────────────────────────────────
// Raiz de composicion.
//
// Este es el UNICO archivo que conoce simultaneamente el nucleo y los
// adaptadores. Es donde se enchufan los puertos. Si aparece logica de
// negocio aqui, esta en el lugar equivocado.
// ─────────────────────────────────────────────────────────────────────

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services.AddDbContext<ArgosDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
    ConnectionMultiplexer.Connect(
        builder.Configuration.GetConnectionString("Redis")!));

// Puertos -> adaptadores
builder.Services.AddScoped<ITicketRepository, EfTicketRepository>();
builder.Services.AddSingleton<IAnalysisQueue, RedisAnalysisQueue>();

var logAgente = LoggerFactory.Create(b => b.AddConsole())
    .CreateLogger("AgentPolicies");

builder.Services.AddHttpClient<IAgentClient, ArgosAgentHttpClient>(c =>
    {
        c.BaseAddress = new Uri(builder.Configuration["Agent:BaseUrl"]!);
        // Cubre la cadena completa de reintentos (hasta 4 intentos de
        // 75s c/u, ver ResiliencePolicies); el limite por intento lo
        // pone la politica de Timeout, no este valor.
        c.Timeout = TimeSpan.FromSeconds(320);
    })
    .AddPolicyHandler(ResiliencePolicies.Retry(logAgente))
    .AddPolicyHandler(ResiliencePolicies.CircuitBreaker(logAgente))
    .AddPolicyHandler(ResiliencePolicies.Timeout());

// Casos de uso
builder.Services.AddScoped<RegisterTicketHandler>();
builder.Services.AddScoped<AnalyzeTicketHandler>();

builder.Services.AddHostedService<AnalysisWorker>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHealthChecks();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration["Cors:Origin"] ?? "http://localhost:3000")
    .AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// Migraciones y secuencia de numeracion al arranque (solo para el demo;
// en produccion las migraciones son un paso separado del pipeline).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ArgosDbContext>();
    await db.Database.MigrateAsync();
    await db.Database.ExecuteSqlRawAsync(
        "CREATE SEQUENCE IF NOT EXISTS ticket_numero_seq START 1");
}

app.UseSerilogRequestLogging();
app.UseCors();
app.UseSwagger();
app.UseSwaggerUI();

// Las excepciones de dominio son errores del cliente (422), no fallas
// del servidor. Traducirlas aqui evita ensuciar los casos de uso.
app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (DomainException ex)
    {
        ctx.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        await ctx.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
});

app.MapHealthChecks("/health");
app.MapTicketEndpoints();

app.Run();

public partial class Program { }   // para WebApplicationFactory en tests
