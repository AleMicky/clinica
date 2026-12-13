using Clinica.Api.Data;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;
using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Modules.Recepcion.Admision.Entity;
using Clinica.Api.Modules.Recepcion.Admision.Enums;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Services;

/// <summary>
/// La admisión es la "cuenta" de la emergencia: sus líneas (servicios e insumos) se facturan juntas al dar el alta.
/// Si la emergencia no tiene admisión, se crea al registrar el primer servicio o insumo. No abre transacciones.
/// </summary>
public sealed class EmergenciaAdmision(
    AppDbContext dbContext,
    ICorrelativoService correlativoService,
    ICurrentUserService currentUser)
{
    /// <summary>Devuelve la admisión de la emergencia (creándola si falta) y verifica que siga abierta.</summary>
    public async Task<Admision> AsegurarAsync(Emergencia emergencia, CancellationToken ct)
    {
        if (emergencia.AdmisionId is int id)
        {
            var existente = await dbContext.Admisiones.FirstAsync(x => x.Id == id, ct);
            ValidarAbierta(existente);
            return existente;
        }

        var recepcionistaId = await ResolverEmpleadoAsync(ct);
        var ahora = DateTime.UtcNow;
        var correlativo = await correlativoService.GenerarAsync(
            new GenerarCorrelativoRequest { Codigo = "ADM", Gestion = ahora.Year, Prefijo = "ADM", Longitud = 6 }, ct);

        var admision = new Admision
        {
            Numero = correlativo.NumeroFormateado,
            PacienteId = emergencia.PacienteId,
            RecepcionistaId = recepcionistaId,
            FechaHora = ahora,
            Estado = EstadoAdmision.Confirmada,
            Observacion = $"Emergencia {emergencia.Numero}",
            Activo = true
        };
        dbContext.Admisiones.Add(admision);
        await dbContext.SaveChangesAsync(ct);

        emergencia.AdmisionId = admision.Id;
        await dbContext.SaveChangesAsync(ct);
        return admision;
    }

    /// <summary>
    /// Se pueden registrar cargos mientras la emergencia está en curso o, si el paciente pasó a internación,
    /// mientras esa internación siga activa (la cuenta continúa hasta su alta).
    /// </summary>
    public async Task ValidarAdmiteCargosAsync(Emergencia emergencia, string cargos, CancellationToken ct)
    {
        if (emergencia.Estado is EstadoEmergencia.EnEspera or EstadoEmergencia.EnAtencion) return;

        if (emergencia.Estado == EstadoEmergencia.Internado &&
            await dbContext.Set<Internacion>().AnyAsync(
                i => i.Activo && i.EmergenciaId == emergencia.Id && i.Estado == EstadoInternacion.Activa, ct))
            return;

        throw new ConflictException($"La emergencia ya está cerrada: no se pueden registrar más {cargos}.");
    }

    /// <summary>Una vez enviada a venta (o cancelada) la cuenta no admite cambios: lo facturado ya no se puede tocar aquí.</summary>
    public static void ValidarAbierta(Admision admision)
    {
        if (admision.Estado == EstadoAdmision.EnviadaVenta)
            throw new ConflictException(
                $"La cuenta ya se envió a caja (admisión {admision.Numero}): no admite cambios desde Emergencias.");
        if (admision.Estado == EstadoAdmision.Cancelada)
            throw new ConflictException($"La admisión {admision.Numero} está cancelada.");
    }

    private async Task<int> ResolverEmpleadoAsync(CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var empleadoId = userId is null
            ? 0
            : await dbContext.Users
                .Where(u => u.Id == userId.Value)
                .Join(dbContext.Empleados.Where(e => e.Activo), u => u.PersonaId, e => e.PersonaId, (_, e) => e.Id)
                .FirstOrDefaultAsync(ct);

        return empleadoId > 0
            ? empleadoId
            : throw new BusinessException(
                "Su usuario no tiene un empleado asociado: no se puede abrir la cuenta de la emergencia. " +
                "Vincule la emergencia a una admisión existente o pida que le asignen un empleado.");
    }
}
