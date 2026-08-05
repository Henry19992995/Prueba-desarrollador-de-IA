using Argos.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Argos.Infrastructure.Persistence;

public sealed class ArgosDbContext(DbContextOptions<ArgosDbContext> options) : DbContext(options)
{
    public DbSet<Ticket> Tickets => Set<Ticket>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Ticket>(t =>
        {
            t.ToTable("tickets");
            t.HasKey(x => x.Id);
            t.Property(x => x.Id).ValueGeneratedNever();   // Id lo genera el dominio
            t.Property(x => x.Numero).HasMaxLength(32).IsRequired();
            t.HasIndex(x => x.Numero).IsUnique();
            t.Property(x => x.ClienteNombre).HasMaxLength(200).IsRequired();
            t.Property(x => x.ClienteEmail).HasMaxLength(160).IsRequired();
            t.HasIndex(x => x.ClienteEmail);
            t.Property(x => x.Empresa).HasMaxLength(200).IsRequired();
            t.Property(x => x.Asunto).HasMaxLength(240).IsRequired();
            t.Property(x => x.Descripcion).HasMaxLength(8000).IsRequired();
            t.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);

            t.HasMany(x => x.Analisis)
                .WithOne()
                .HasForeignKey(a => a.TicketId)
                .OnDelete(DeleteBehavior.Cascade);

            // Coleccion encapsulada: el dominio solo expone
            // IReadOnlyList<TicketAnalysis> (una propiedad calculada sin
            // setter) respaldada por el campo privado _analisis. EF Core
            // materializa directo sobre el campo, sin pasar por un
            // setter que el dominio no expone a proposito.
            t.Navigation(x => x.Analisis).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<TicketAnalysis>(a =>
        {
            a.ToTable("ticket_analysis");
            a.HasKey(x => x.Id);
            // El Id lo genera el dominio (Guid.NewGuid() al construir).
            // Sin esto, EF asume que una clave ya asignada significa
            // "fila existente" cuando descubre el analisis a traves de
            // la coleccion del ticket, emite un UPDATE en vez de un
            // INSERT y falla con DbUpdateConcurrencyException.
            a.Property(x => x.Id).ValueGeneratedNever();
            // Append-only: una fila por version, nunca se actualiza.
            a.HasIndex(x => new { x.TicketId, x.Version }).IsUnique();
            a.Property(x => x.EstadoAnimo).HasConversion<string>().HasMaxLength(20);
            a.Property(x => x.Impacto).HasConversion<string>().HasMaxLength(20);
            a.Property(x => x.TipoIncidente).HasMaxLength(40);
            a.Property(x => x.PrioridadSugerida).HasConversion<string>().HasMaxLength(10);
            a.Property(x => x.PrioridadRegla).HasMaxLength(200);
            a.Property(x => x.Origen).HasMaxLength(20);
            a.Property(x => x.PromptVersion).HasMaxLength(20);
            a.Property(x => x.ResumenEjecutivo).HasMaxLength(2000);
            a.Property(x => x.RespuestaSugerida).HasMaxLength(4000);
            a.Property(x => x.AnimoEvidencia).HasMaxLength(500);
            a.Property(x => x.ImpactoEvidencia).HasMaxLength(500);
            a.Property(x => x.TipoEvidencia).HasMaxLength(500);
        });
    }
}
