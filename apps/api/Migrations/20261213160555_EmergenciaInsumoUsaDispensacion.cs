using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clinica.Api.Migrations
{
    /// <inheritdoc />
    public partial class EmergenciaInsumoUsaDispensacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EmergenciasInsumos_MovimientosInventario_MovimientoInventarioId",
                table: "EmergenciasInsumos");

            migrationBuilder.RenameColumn(
                name: "MovimientoInventarioId",
                table: "EmergenciasInsumos",
                newName: "DispensacionId");

            migrationBuilder.RenameIndex(
                name: "IX_EmergenciasInsumos_MovimientoInventarioId",
                table: "EmergenciasInsumos",
                newName: "IX_EmergenciasInsumos_DispensacionId");

            // Los valores previos eran ids de movimientos de inventario, no de dispensaciones.
            migrationBuilder.Sql("UPDATE EmergenciasInsumos SET DispensacionId = NULL");

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioUnitario",
                table: "EmergenciasInsumos",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddForeignKey(
                name: "FK_EmergenciasInsumos_Farmacia_Dispensaciones_DispensacionId",
                table: "EmergenciasInsumos",
                column: "DispensacionId",
                principalTable: "Farmacia_Dispensaciones",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EmergenciasInsumos_Farmacia_Dispensaciones_DispensacionId",
                table: "EmergenciasInsumos");

            migrationBuilder.DropColumn(
                name: "PrecioUnitario",
                table: "EmergenciasInsumos");

            migrationBuilder.RenameColumn(
                name: "DispensacionId",
                table: "EmergenciasInsumos",
                newName: "MovimientoInventarioId");

            migrationBuilder.RenameIndex(
                name: "IX_EmergenciasInsumos_DispensacionId",
                table: "EmergenciasInsumos",
                newName: "IX_EmergenciasInsumos_MovimientoInventarioId");

            migrationBuilder.AddForeignKey(
                name: "FK_EmergenciasInsumos_MovimientosInventario_MovimientoInventarioId",
                table: "EmergenciasInsumos",
                column: "MovimientoInventarioId",
                principalTable: "MovimientosInventario",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
