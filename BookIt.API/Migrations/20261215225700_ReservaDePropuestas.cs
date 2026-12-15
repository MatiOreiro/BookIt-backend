using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookIt.API.Migrations
{
    /// <inheritdoc />
    public partial class ReservaDePropuestas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaEvento",
                table: "Propuestas",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaRechazo",
                table: "PropuestaItems",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReservaId",
                table: "PropuestaItems",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PropuestaItems_ReservaId",
                table: "PropuestaItems",
                column: "ReservaId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_PropuestaItems_Reservas_ReservaId",
                table: "PropuestaItems",
                column: "ReservaId",
                principalTable: "Reservas",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PropuestaItems_Reservas_ReservaId",
                table: "PropuestaItems");

            migrationBuilder.DropIndex(
                name: "IX_PropuestaItems_ReservaId",
                table: "PropuestaItems");

            migrationBuilder.DropColumn(
                name: "FechaEvento",
                table: "Propuestas");

            migrationBuilder.DropColumn(
                name: "FechaRechazo",
                table: "PropuestaItems");

            migrationBuilder.DropColumn(
                name: "ReservaId",
                table: "PropuestaItems");

        }
    }
}
