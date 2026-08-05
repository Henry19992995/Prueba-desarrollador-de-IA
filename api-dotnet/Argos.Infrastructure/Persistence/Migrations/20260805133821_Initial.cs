using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Argos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tickets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Numero = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ClienteNombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ClienteEmail = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Empresa = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Asunto = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    Estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreadoEn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ActualizadoEn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tickets", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ticket_analysis",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    EstadoAnimo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AnimoNivel = table.Column<int>(type: "integer", nullable: false),
                    AnimoConfianza = table.Column<decimal>(type: "numeric", nullable: false),
                    AnimoEvidencia = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Impacto = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ImpactoConfianza = table.Column<decimal>(type: "numeric", nullable: false),
                    ImpactoEvidencia = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    TipoIncidente = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    TipoEvidencia = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    PrioridadSugerida = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    PrioridadRegla = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ReincidenciaDeclarada = table.Column<bool>(type: "boolean", nullable: false),
                    RiesgoContractual = table.Column<bool>(type: "boolean", nullable: false),
                    RequiereRevision = table.Column<bool>(type: "boolean", nullable: false),
                    NotificarLider = table.Column<bool>(type: "boolean", nullable: false),
                    ResumenEjecutivo = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    RespuestaSugerida = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    ConfianzaMin = table.Column<decimal>(type: "numeric", nullable: false),
                    Origen = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PromptVersion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    LatenciaMs = table.Column<double>(type: "double precision", nullable: true),
                    TokensIn = table.Column<int>(type: "integer", nullable: true),
                    TokensOut = table.Column<int>(type: "integer", nullable: true),
                    CreadoEn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ticket_analysis", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ticket_analysis_tickets_TicketId",
                        column: x => x.TicketId,
                        principalTable: "tickets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ticket_analysis_TicketId_Version",
                table: "ticket_analysis",
                columns: new[] { "TicketId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tickets_ClienteEmail",
                table: "tickets",
                column: "ClienteEmail");

            migrationBuilder.CreateIndex(
                name: "IX_tickets_Numero",
                table: "tickets",
                column: "Numero",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ticket_analysis");

            migrationBuilder.DropTable(
                name: "tickets");
        }
    }
}
