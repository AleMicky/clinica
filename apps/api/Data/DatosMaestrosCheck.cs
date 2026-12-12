using Clinica.Api.Shared.Constants;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Data;

public static class DatosMaestrosCheck
{
    /// <summary>
    /// Revisa que existan los datos maestros que usan los flujos automáticos y los lista en el log.
    /// No detiene el arranque: sirve para detectar rápido una base sin sembrar.
    /// </summary>
    public static async Task ValidateRequiredDataAsync(this WebApplication app)
    {
        try
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var faltantes = await ObtenerFaltantesAsync(db);

            if (faltantes.Count == 0)
            {
                app.Logger.LogInformation("Datos maestros requeridos: completos.");
                return;
            }

            app.Logger.LogWarning(
                "Faltan {Cantidad} datos maestros requeridos. Ejecute los seeds (RunSeeds=true):{Detalle}",
                faltantes.Count,
                Environment.NewLine + " - " + string.Join(Environment.NewLine + " - ", faltantes));
        }
        catch (Exception ex)
        {
            app.Logger.LogWarning(ex, "No se pudo validar los datos maestros requeridos.");
        }
    }

    public static async Task<List<string>> ObtenerFaltantesAsync(AppDbContext db)
    {
        var faltantes = new List<string>();

        if (!await db.Monedas.AnyAsync(m => m.EsBase && m.Activo))
            faltantes.Add("Moneda base");

        if (!await db.MetodosPago.AnyAsync(m => m.Activo))
            faltantes.Add("Al menos un método de pago activo");

        if (!await db.Servicio.AnyAsync(s => s.Activo &&
                (s.Codigo == DatosMaestros.ServicioFarmaciaCodigo ||
                 s.Codigo == DatosMaestros.ServicioFarmaciaLegadoCodigo)))
            faltantes.Add($"Servicio de farmacia ({DatosMaestros.ServicioFarmaciaCodigo})");

        if (!await db.Pacientes.AnyAsync(p =>
                p.NumeroHistoriaClinica == DatosMaestros.PacienteMostradorHistoriaClinica && p.Activo))
            faltantes.Add($"Paciente de mostrador ({DatosMaestros.PacienteMostradorHistoriaClinica})");

        var conceptos = new (string Tipo, string Concepto)[]
        {
            (DatosMaestros.TipoCajaIngreso, "ING-FAR"),
            (DatosMaestros.TipoCajaIngreso, DatosMaestros.ConceptoIngresoOtros),
            (DatosMaestros.TipoCajaEgreso, DatosMaestros.ConceptoEgresoDevolucion)
        };

        foreach (var (tipo, concepto) in conceptos)
        {
            var existe = await db.ConceptosMovimientoCaja.AnyAsync(c =>
                c.Activo && c.Codigo == concepto && c.TipoMovimientoCaja.Codigo == tipo);

            if (!existe)
                faltantes.Add($"Concepto de caja {concepto}");
        }

        var tiposExistentes = await db.TiposMovimientoInventario
            .Where(t => t.Activo)
            .Select(t => t.Codigo)
            .ToListAsync();

        faltantes.AddRange(DatosMaestros.TiposMovimientoInventarioIntegrados
            .Where(codigo => !tiposExistentes.Contains(codigo))
            .Select(codigo => $"Tipo de movimiento de inventario {codigo}"));

        return faltantes;
    }
}
