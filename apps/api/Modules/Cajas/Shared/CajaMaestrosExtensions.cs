using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Entity;
using Clinica.Api.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.Cajas.Shared;

public static class CajaMaestrosExtensions
{
    /// <summary>
    /// Obtiene el tipo y concepto de movimiento de caja. Los crea el seed TipoMovimientoCajaSeed;
    /// si faltan se informa en lugar de crearlos silenciosamente.
    /// </summary>
    public static async Task<(TipoMovimientoCaja Tipo, ConceptoMovimientoCaja Concepto)> ObtenerConceptoCajaAsync(
        this AppDbContext dbContext,
        string tipoCodigo,
        string conceptoCodigo,
        CancellationToken cancellationToken)
    {
        var tipo = await dbContext.TiposMovimientoCaja
            .FirstOrDefaultAsync(t => t.Codigo == tipoCodigo && t.Activo, cancellationToken)
            ?? throw FaltaDatoMaestro($"el tipo de movimiento de caja '{tipoCodigo}'");

        var concepto = await dbContext.ConceptosMovimientoCaja
            .FirstOrDefaultAsync(
                c => c.TipoMovimientoCajaId == tipo.Id && c.Codigo == conceptoCodigo && c.Activo,
                cancellationToken)
            ?? throw FaltaDatoMaestro($"el concepto de caja '{conceptoCodigo}'");

        return (tipo, concepto);
    }

    public static BusinessException FaltaDatoMaestro(string descripcion) =>
        new($"Falta {descripcion} en la configuración del sistema. " +
            "Ejecute los seeds (RunSeeds=true) o créelo en Parámetros.");
}
