using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clinica.Api.Migrations
{
    /// <inheritdoc />
    public partial class LoteVencimientoEntradasYConcurrenciaInventario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaVencimiento",
                table: "MovimientosInventarioDetalles",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NumeroLote",
                table: "MovimientosInventarioDetalles",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "MovimientosInventario",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "ExistenciasPartidas",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Existencias",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FechaVencimiento",
                table: "MovimientosInventarioDetalles");

            migrationBuilder.DropColumn(
                name: "NumeroLote",
                table: "MovimientosInventarioDetalles");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "MovimientosInventario");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "ExistenciasPartidas");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Existencias");
        }
    }
}
