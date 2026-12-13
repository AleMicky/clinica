using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clinica.Api.Migrations
{
    /// <inheritdoc />
    public partial class DevolucionCobroNegocioYMovimientoAutomatico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "EsAutomatico",
                table: "MovimientosCaja",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaHoraAnulacion",
                table: "DevolucionesCobro",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MontoMonedaBase",
                table: "DevolucionesCobro",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "MotivoAnulacion",
                table: "DevolucionesCobro",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TipoCambio",
                table: "DevolucionesCobro",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 1m);

            // Devoluciones previas: se registraron en un solo importe, sin tipo de cambio.
            migrationBuilder.Sql(
                "UPDATE DevolucionesCobro SET MontoMonedaBase = Monto WHERE MontoMonedaBase = 0");

            // Movimientos que generó el sistema al cobrar o anular: se reconocen por la referencia del cobro.
            // Sin esto, el arqueo de un turno abierto los contaría como ajustes manuales de efectivo.
            migrationBuilder.Sql(
                @"UPDATE MovimientosCaja SET EsAutomatico = 1
                  WHERE Referencia IS NOT NULL
                    AND (Referencia IN (SELECT Numero FROM Cobros)
                         OR Referencia IN (SELECT Referencia FROM CobroDetalles WHERE Referencia IS NOT NULL))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EsAutomatico",
                table: "MovimientosCaja");

            migrationBuilder.DropColumn(
                name: "FechaHoraAnulacion",
                table: "DevolucionesCobro");

            migrationBuilder.DropColumn(
                name: "MontoMonedaBase",
                table: "DevolucionesCobro");

            migrationBuilder.DropColumn(
                name: "MotivoAnulacion",
                table: "DevolucionesCobro");

            migrationBuilder.DropColumn(
                name: "TipoCambio",
                table: "DevolucionesCobro");
        }
    }
}
