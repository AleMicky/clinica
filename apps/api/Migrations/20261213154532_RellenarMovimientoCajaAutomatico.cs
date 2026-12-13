using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Clinica.Api.Migrations
{
    /// <inheritdoc />
    public partial class RellenarMovimientoCajaAutomatico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Completa el relleno de DevolucionCobroNegocioYMovimientoAutomatico, que solo reconocía los
            // movimientos cuya referencia era el número del cobro o la de un detalle de cobro. Los del cobro
            // de mostrador (Farmacia) también se asientan con el número de la dispensación o su comprobante,
            // y llevan observaciones propias. Sin marcarlos, el arqueo de un turno abierto los contaría como
            // ajustes manuales de efectivo, encima de los cobros que ya suma.
            // Es idempotente: solo toca filas aún sin marcar.
            migrationBuilder.Sql(
                @"UPDATE MovimientosCaja SET EsAutomatico = 1
                  WHERE EsAutomatico = 0
                    AND (
                         (Referencia IS NOT NULL AND (
                              Referencia IN (SELECT Numero FROM Cobros)
                           OR Referencia IN (SELECT Referencia FROM CobroDetalles WHERE Referencia IS NOT NULL)
                           OR Referencia IN (SELECT Numero FROM Farmacia_Dispensaciones)
                           OR Referencia IN (SELECT ComprobanteCobro FROM Farmacia_Dispensaciones WHERE ComprobanteCobro IS NOT NULL)))
                      OR Observacion LIKE N'Anulación de cobro %'
                      OR Observacion LIKE N'Anulación de dispensación %'
                      OR Observacion LIKE N'Cobro de dispensación %'
                      OR Observacion LIKE N'Confirmación de cobro %'
                    )");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
