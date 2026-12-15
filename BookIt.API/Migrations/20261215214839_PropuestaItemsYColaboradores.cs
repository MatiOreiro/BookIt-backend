using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookIt.API.Migrations
{
    /// <inheritdoc />
    public partial class PropuestaItemsYColaboradores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ShareToken",
                table: "Propuestas",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Propuestas",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "PropuestaColaboradores",
                columns: table => new
                {
                    PropuestaId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FechaSolicitud = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropuestaColaboradores", x => new { x.PropuestaId, x.UserId });
                    table.ForeignKey(
                        name: "FK_PropuestaColaboradores_Propuestas_PropuestaId",
                        column: x => x.PropuestaId,
                        principalTable: "Propuestas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PropuestaColaboradores_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PropuestaItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PropuestaId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    EsSalon = table.Column<bool>(type: "boolean", nullable: false),
                    PrecioReferencia = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    FechaAgregado = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropuestaItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PropuestaItems_Propuestas_PropuestaId",
                        column: x => x.PropuestaId,
                        principalTable: "Propuestas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PropuestaItems_Services_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Propuestas_ShareToken",
                table: "Propuestas",
                column: "ShareToken",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PropuestaColaboradores_UserId",
                table: "PropuestaColaboradores",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_PropuestaItems_PropuestaId_ServiceId",
                table: "PropuestaItems",
                columns: new[] { "PropuestaId", "ServiceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PropuestaItems_ServiceId",
                table: "PropuestaItems",
                column: "ServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_PropuestaItems_UnSalon",
                table: "PropuestaItems",
                column: "PropuestaId",
                unique: true,
                filter: "\"EsSalon\"");

            // Copiar las propuestas existentes antes de eliminar la estructura anterior.
            // No se guardaba el precio original, así que PrecioReferencia queda vacío.
            migrationBuilder.Sql("""
                INSERT INTO "PropuestaItems" ("Id","PropuestaId","ServiceId","EsSalon","PrecioReferencia","FechaAgregado")
                SELECT gen_random_uuid(), "Id", "SalonId", TRUE, NULL::numeric, "FechaCreacion" FROM "Propuestas"
                UNION ALL
                SELECT gen_random_uuid(), ps."PropuestaId", ps."ServiceId", FALSE, NULL::numeric, p."FechaCreacion"
                FROM "PropuestaServicios" ps JOIN "Propuestas" p ON p."Id" = ps."PropuestaId";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Propuestas_Services_SalonId",
                table: "Propuestas");

            migrationBuilder.DropTable(
                name: "PropuestaServicios");

            migrationBuilder.DropIndex(
                name: "IX_Propuestas_SalonId",
                table: "Propuestas");

            migrationBuilder.DropColumn(
                name: "SalonId",
                table: "Propuestas");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PropuestaColaboradores");

            migrationBuilder.DropIndex(
                name: "IX_Propuestas_ShareToken",
                table: "Propuestas");

            migrationBuilder.DropColumn(
                name: "ShareToken",
                table: "Propuestas");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "Propuestas");

            migrationBuilder.AddColumn<Guid>(
                name: "SalonId",
                table: "Propuestas",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "PropuestaServicios",
                columns: table => new
                {
                    PropuestaId = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropuestaServicios", x => new { x.PropuestaId, x.ServiceId });
                    table.ForeignKey(
                        name: "FK_PropuestaServicios_Propuestas_PropuestaId",
                        column: x => x.PropuestaId,
                        principalTable: "Propuestas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PropuestaServicios_Services_ServiceId",
                        column: x => x.ServiceId,
                        principalTable: "Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                UPDATE "Propuestas" p SET "SalonId" = i."ServiceId"
                FROM "PropuestaItems" i WHERE i."PropuestaId" = p."Id" AND i."EsSalon";
                INSERT INTO "PropuestaServicios" ("PropuestaId","ServiceId")
                SELECT "PropuestaId", "ServiceId" FROM "PropuestaItems" WHERE NOT "EsSalon";
                """);

            migrationBuilder.DropTable(
                name: "PropuestaItems");

            migrationBuilder.CreateIndex(
                name: "IX_Propuestas_SalonId",
                table: "Propuestas",
                column: "SalonId");

            migrationBuilder.CreateIndex(
                name: "IX_PropuestaServicios_ServiceId",
                table: "PropuestaServicios",
                column: "ServiceId");

            migrationBuilder.AddForeignKey(
                name: "FK_Propuestas_Services_SalonId",
                table: "Propuestas",
                column: "SalonId",
                principalTable: "Services",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
