using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clinica.Api.Migrations
{
    /// <inheritdoc />
    public partial class EmergenciaInternacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EmergenciaId",
                table: "Internaciones",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Internaciones_EmergenciaId",
                table: "Internaciones",
                column: "EmergenciaId");

            migrationBuilder.AddForeignKey(
                name: "FK_Internaciones_Emergencias_EmergenciaId",
                table: "Internaciones",
                column: "EmergenciaId",
                principalTable: "Emergencias",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Internaciones_Emergencias_EmergenciaId",
                table: "Internaciones");

            migrationBuilder.DropIndex(
                name: "IX_Internaciones_EmergenciaId",
                table: "Internaciones");

            migrationBuilder.DropColumn(
                name: "EmergenciaId",
                table: "Internaciones");
        }
    }
}
