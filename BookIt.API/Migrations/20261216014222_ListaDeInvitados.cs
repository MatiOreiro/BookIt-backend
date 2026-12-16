using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookIt.API.Migrations
{
    /// <inheritdoc />
    public partial class ListaDeInvitados : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Invitaciones",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PropuestaId = table.Column<Guid>(type: "uuid", nullable: false),
                    Token = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Abierta = table.Column<bool>(type: "boolean", nullable: false),
                    FechaCreacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invitaciones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Invitaciones_Propuestas_PropuestaId",
                        column: x => x.PropuestaId,
                        principalTable: "Propuestas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InvitacionAperturas",
                columns: table => new
                {
                    InvitacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    VisitanteId = table.Column<Guid>(type: "uuid", nullable: false),
                    Fecha = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvitacionAperturas", x => new { x.InvitacionId, x.VisitanteId });
                    table.ForeignKey(
                        name: "FK_InvitacionAperturas_Invitaciones_InvitacionId",
                        column: x => x.InvitacionId,
                        principalTable: "Invitaciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InvitacionRespuestas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InvitacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    EnvioId = table.Column<Guid>(type: "uuid", nullable: false),
                    Codigo = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Asiste = table.Column<bool>(type: "boolean", nullable: false),
                    FechaRespuesta = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FechaActualizacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvitacionRespuestas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvitacionRespuestas_Invitaciones_InvitacionId",
                        column: x => x.InvitacionId,
                        principalTable: "Invitaciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InvitacionPersonas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RespuestaId = table.Column<Guid>(type: "uuid", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EsTitular = table.Column<bool>(type: "boolean", nullable: false),
                    Orden = table.Column<int>(type: "integer", nullable: false),
                    NoAlcohol = table.Column<bool>(type: "boolean", nullable: false),
                    Vegetariano = table.Column<bool>(type: "boolean", nullable: false),
                    Vegano = table.Column<bool>(type: "boolean", nullable: false),
                    Celiaco = table.Column<bool>(type: "boolean", nullable: false),
                    Otra = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvitacionPersonas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvitacionPersonas_InvitacionRespuestas_RespuestaId",
                        column: x => x.RespuestaId,
                        principalTable: "InvitacionRespuestas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Invitaciones_PropuestaId",
                table: "Invitaciones",
                column: "PropuestaId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invitaciones_Token",
                table: "Invitaciones",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvitacionPersonas_RespuestaId",
                table: "InvitacionPersonas",
                column: "RespuestaId");

            migrationBuilder.CreateIndex(
                name: "IX_InvitacionRespuestas_Codigo",
                table: "InvitacionRespuestas",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvitacionRespuestas_InvitacionId_EnvioId",
                table: "InvitacionRespuestas",
                columns: new[] { "InvitacionId", "EnvioId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvitacionAperturas");

            migrationBuilder.DropTable(
                name: "InvitacionPersonas");

            migrationBuilder.DropTable(
                name: "InvitacionRespuestas");

            migrationBuilder.DropTable(
                name: "Invitaciones");

        }
    }
}
