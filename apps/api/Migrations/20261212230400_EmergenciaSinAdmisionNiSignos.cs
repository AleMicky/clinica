using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clinica.Api.Migrations
{
    /// <inheritdoc />
    public partial class EmergenciaSinAdmisionNiSignos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FrecuenciaCardiaca",
                table: "Emergencias");

            migrationBuilder.DropColumn(
                name: "FrecuenciaRespiratoria",
                table: "Emergencias");

            migrationBuilder.DropColumn(
                name: "PresionDiastolica",
                table: "Emergencias");

            migrationBuilder.DropColumn(
                name: "PresionSistolica",
                table: "Emergencias");

            migrationBuilder.DropColumn(
                name: "SaturacionOxigeno",
                table: "Emergencias");

            migrationBuilder.DropColumn(
                name: "Temperatura",
                table: "Emergencias");

            migrationBuilder.AlterColumn<int>(
                name: "AdmisionId",
                table: "Internaciones",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "AdmisionId",
                table: "Emergencias",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "AdmisionId",
                table: "Internaciones",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "AdmisionId",
                table: "Emergencias",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FrecuenciaCardiaca",
                table: "Emergencias",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FrecuenciaRespiratoria",
                table: "Emergencias",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PresionDiastolica",
                table: "Emergencias",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PresionSistolica",
                table: "Emergencias",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SaturacionOxigeno",
                table: "Emergencias",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Temperatura",
                table: "Emergencias",
                type: "decimal(4,1)",
                precision: 4,
                scale: 1,
                nullable: true);
        }
    }
}
