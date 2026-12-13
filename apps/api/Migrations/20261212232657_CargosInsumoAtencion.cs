using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clinica.Api.Migrations
{
    /// <inheritdoc />
    public partial class CargosInsumoAtencion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CargosInsumo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Numero = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    EmergenciaId = table.Column<int>(type: "int", nullable: true),
                    InternacionId = table.Column<int>(type: "int", nullable: true),
                    PacienteId = table.Column<int>(type: "int", nullable: false),
                    AdmisionId = table.Column<int>(type: "int", nullable: true),
                    AlmacenId = table.Column<int>(type: "int", nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Total = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Estado = table.Column<int>(type: "int", nullable: false),
                    ComprobanteCobro = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    FechaCobro = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MovimientoInventarioId = table.Column<int>(type: "int", nullable: true),
                    MotivoAnulacion = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FechaCreacion = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FechaModificacion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreadoPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ModificadoPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Activo = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CargosInsumo", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CargosInsumo_Almacenes_AlmacenId",
                        column: x => x.AlmacenId,
                        principalTable: "Almacenes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CargosInsumo_Pacientes_PacienteId",
                        column: x => x.PacienteId,
                        principalTable: "Pacientes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CargosInsumoDetalle",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CargoInsumoId = table.Column<int>(type: "int", nullable: false),
                    ProductoId = table.Column<int>(type: "int", nullable: false),
                    PartidaInventarioId = table.Column<int>(type: "int", nullable: true),
                    Cantidad = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    PrecioUnitario = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    FechaCreacion = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FechaModificacion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreadoPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ModificadoPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Activo = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CargosInsumoDetalle", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CargosInsumoDetalle_CargosInsumo_CargoInsumoId",
                        column: x => x.CargoInsumoId,
                        principalTable: "CargosInsumo",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CargosInsumoDetalle_Productos_ProductoId",
                        column: x => x.ProductoId,
                        principalTable: "Productos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CargosInsumo_AlmacenId",
                table: "CargosInsumo",
                column: "AlmacenId");

            migrationBuilder.CreateIndex(
                name: "IX_CargosInsumo_EmergenciaId",
                table: "CargosInsumo",
                column: "EmergenciaId");

            migrationBuilder.CreateIndex(
                name: "IX_CargosInsumo_InternacionId",
                table: "CargosInsumo",
                column: "InternacionId");

            migrationBuilder.CreateIndex(
                name: "IX_CargosInsumo_Numero",
                table: "CargosInsumo",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CargosInsumo_PacienteId",
                table: "CargosInsumo",
                column: "PacienteId");

            migrationBuilder.CreateIndex(
                name: "IX_CargosInsumoDetalle_CargoInsumoId",
                table: "CargosInsumoDetalle",
                column: "CargoInsumoId");

            migrationBuilder.CreateIndex(
                name: "IX_CargosInsumoDetalle_ProductoId",
                table: "CargosInsumoDetalle",
                column: "ProductoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CargosInsumoDetalle");

            migrationBuilder.DropTable(
                name: "CargosInsumo");
        }
    }
}
