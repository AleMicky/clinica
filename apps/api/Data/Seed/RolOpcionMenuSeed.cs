using Clinica.Api.Modules.Seguridad.OpcionMenu.Entity;
using Clinica.Api.Modules.Seguridad.Roles.Entity;
using Clinica.Api.Shared.Constants;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Data.Seed;

public static class RolOpcionMenuSeed
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();

        var dbContext = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var adminRol = await dbContext.Roles
            .FirstOrDefaultAsync(r => r.NormalizedName == "ADMINISTRADOR" || r.Name == "Administrador");

        if (adminRol == null)
        {
            return;
        }

        var opciones = await dbContext.OpcionesMenu
            .Where(o => o.Activo)
            .ToListAsync();

        var asignacionesExistentes = await dbContext.Set<RolOpcionMenu>()
            .Where(x => x.RolId == adminRol.Id)
            .Select(x => x.OpcionMenuId)
            .ToListAsync();

        var asignacionesSet = new HashSet<int>(asignacionesExistentes);
        var nuevasAsignaciones = new List<RolOpcionMenu>();

        foreach (var opcion in opciones)
        {
            if (!asignacionesSet.Contains(opcion.Id))
            {
                nuevasAsignaciones.Add(new RolOpcionMenu
                {
                    RolId = adminRol.Id,
                    OpcionMenuId = opcion.Id,
                    Activo = true,
                    FechaCreacion = DateTime.UtcNow,
                    CreadoPor = "Seed"
                });
            }
        }

        if (nuevasAsignaciones.Count > 0)
        {
            await dbContext.Set<RolOpcionMenu>().AddRangeAsync(nuevasAsignaciones);
            await dbContext.SaveChangesAsync();
        }

        await AsignarAsync(dbContext, opciones, "CAJA",
        [
            "PRINCIPAL", "INICIO", "CAJA_VENTAS", "MI_TURNO_CAJA", "COBROS", "ARQUEOS_CIERRES", "MOVIMIENTOS_CAJA"
        ]);

        // Caja central: opera y supervisa todas las cajas (la visibilidad global la da RolNombres.VisionGlobalCaja).
        await AsignarAsync(dbContext, opciones, RolNombres.CajaCentral,
        [
            "PRINCIPAL", "INICIO", "CAJA_VENTAS", "COBROS", "REPORTES_COBROS", "ARQUEOS_CIERRES", "MI_TURNO_CAJA",
            "TUR-CA", "MOVIMIENTOS_CAJA", "REPORTES_MOVIMIENTOS", "LIQUIDACIONES"
        ]);

        // Enfermería de quirófano: opera cirugías y consume insumos; consulta pacientes y stock por lectura compartida.
        await AsignarAsync(dbContext, opciones, RolNombres.EnfermeriaQuirofano,
        [
            "PRINCIPAL", "INICIO", "ATENCION_CLINICA", "QUIROFANO_OPERACIONES", "QUIROFANO_CIRUGIAS", "LOGISTICA_ALMACENES",
            "CONSUMOS_INTERNOS"
        ]);

        // Enfermería de internación y emergencias: permisos propios; pacientes y stock en lectura compartida.
        await AsignarAsync(dbContext, opciones, RolNombres.EnfermeriaInternacion,
            ["PRINCIPAL", "INICIO", "ATENCION_CLINICA", "INTERNACION", "CAMAS", "LOGISTICA_ALMACENES", "CONSUMOS_INTERNOS"]);

        await AsignarAsync(dbContext, opciones, RolNombres.Emergencias,
            ["PRINCIPAL", "INICIO", "ATENCION_CLINICA", "EMERGENCIAS", "LOGISTICA_ALMACENES", "CONSUMOS_INTERNOS"]);

        // Tesorería: consulta y reportes; sin opciones de escritura de caja.
        await AsignarAsync(dbContext, opciones, RolNombres.Tesoreria,
        [
            "PRINCIPAL", "INICIO", "CAJA_VENTAS", "REPORTES_VENTAS", "REPORTES_COBROS", "REPORTES_MOVIMIENTOS",
            "LIQUIDACIONES"
        ]);
    }

    private static async Task AsignarAsync(
        AppDbContext dbContext,
        List<OpcionMenu> opciones,
        string rolNombre,
        string[] codigos)
    {
        var rol = await dbContext.Roles
            .FirstOrDefaultAsync(r => r.NormalizedName == rolNombre || r.Name == rolNombre);

        if (rol == null)
            return;

        var permitidos = new HashSet<string>(codigos, StringComparer.OrdinalIgnoreCase);

        var existentes = await dbContext.Set<RolOpcionMenu>()
            .Where(x => x.RolId == rol.Id)
            .Select(x => x.OpcionMenuId)
            .ToListAsync();

        var existentesSet = new HashSet<int>(existentes);

        var nuevas = opciones
            .Where(o => permitidos.Contains(o.Codigo) && !existentesSet.Contains(o.Id))
            .Select(o => new RolOpcionMenu
            {
                RolId = rol.Id,
                OpcionMenuId = o.Id,
                Activo = true,
                FechaCreacion = DateTime.UtcNow,
                CreadoPor = "Seed"
            })
            .ToList();

        if (nuevas.Count == 0)
            return;

        await dbContext.Set<RolOpcionMenu>().AddRangeAsync(nuevas);
        await dbContext.SaveChangesAsync();
    }
}
