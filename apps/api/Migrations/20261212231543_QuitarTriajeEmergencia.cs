using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clinica.Api.Migrations
{
    /// <inheritdoc />
    public partial class QuitarTriajeEmergencia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Emergencias_Estado_Prioridad",
                table: "Emergencias");

            migrationBuilder.DropColumn(
                name: "Prioridad",
                table: "Emergencias");

            migrationBuilder.CreateIndex(
                name: "IX_Emergencias_Estado_FechaHoraIngreso",
                table: "Emergencias",
                columns: new[] { "Estado", "FechaHoraIngreso" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Emergencias_Estado_FechaHoraIngreso",
                table: "Emergencias");

            migrationBuilder.AddColumn<int>(
                name: "Prioridad",
                table: "Emergencias",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Emergencias_Estado_Prioridad",
                table: "Emergencias",
                columns: new[] { "Estado", "Prioridad" });
        }
    }
}
