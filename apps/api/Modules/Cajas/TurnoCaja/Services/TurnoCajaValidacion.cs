using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.Cobro.Services;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using CajaEntity = Clinica.Api.Modules.Cajas.Caja.Entity.Caja;
using EmpleadoEntity = Clinica.Api.Modules.RecursosHumanos.Empleado.Entity.Empleado;
using TurnoCajaEntity = Clinica.Api.Modules.Cajas.TurnoCaja.Entity.TurnoCaja;
using static Clinica.Api.Modules.Cajas.TurnoCaja.Services.TurnoCajaConsulta;

namespace Clinica.Api.Modules.Cajas.TurnoCaja.Services;

/// <summary>Validaciones de caja, empleado y unicidad de turnos abiertos.</summary>
public sealed class TurnoCajaValidacion(AppDbContext dbContext)
{
    private AppDbContext DbContext { get; } = dbContext;
    private DbSet<TurnoCajaEntity> Entities => DbContext.Set<TurnoCajaEntity>();

    public async Task ValidarFksAsync(
        int cajaId,
        int empleadoId,
        CancellationToken cancellationToken)
    {
        var existeCaja = await DbContext.Set<CajaEntity>()
            .AnyAsync(
                x => x.Id == cajaId && x.Activo,
                cancellationToken);

        if (!existeCaja)
            throw new NotFoundException("Caja", cajaId);

        var existeEmpleado = await DbContext.Set<EmpleadoEntity>()
            .AnyAsync(
                x => x.Id == empleadoId && x.Activo,
                cancellationToken);

        if (!existeEmpleado)
            throw new NotFoundException("Empleado", empleadoId);
    }

    public async Task ValidarUnicoAbiertoAsync(
        int cajaId,
        int? excludeId,
        CancellationToken cancellationToken)
    {
        var existeAbierto = excludeId is null
            ? await Entities.AnyAsync(
                x => x.CajaId == cajaId
                     && x.Estado == EstadoTurnoCaja.Abierto,
                cancellationToken)
            : await Entities.AnyAsync(
                x => x.CajaId == cajaId
                     && x.Estado == EstadoTurnoCaja.Abierto
                     && x.Id != excludeId,
                cancellationToken);

        if (existeAbierto)
        {
            throw new ConflictException(
                "La caja ya tiene un turno abierto. " +
                "Cierre el turno vigente antes de abrir uno nuevo.");
        }
    }

    public async Task ValidarEmpleadoSinTurnoAbiertoAsync(
        int empleadoId,
        int? excludeId,
        CancellationToken cancellationToken)
    {
        var query = Entities.Where(x =>
            x.EmpleadoId == empleadoId &&
            x.Estado == EstadoTurnoCaja.Abierto);

        if (excludeId.HasValue)
        {
            query = query.Where(x => x.Id != excludeId.Value);
        }

        var existe = await query.AnyAsync(cancellationToken);

        if (existe)
        {
            throw new ConflictException(
                "El empleado ya tiene un turno de caja abierto.");
        }
    }

    /// <summary>
    /// Un turno solo se cierra si el último arqueo sigue vigente: sin cobros pendientes y sin cobros,
    /// devoluciones o movimientos nuevos, anulados o modificados después del arqueo. Si algo cambió, hay que
    /// registrar un nuevo arqueo (que reemplaza al anterior).
    /// </summary>
    public async Task ValidarArqueoVigenteParaCierreAsync(
        int turnoId,
        DateTime fechaArqueo,
        CancellationToken cancellationToken)
    {
        var pendientes = await DbContext.Cobros
            .AsNoTracking()
            .CountAsync(
                x => x.TurnoCajaId == turnoId &&
                     x.Activo &&
                     x.Estado == EstadoCobro.Registrado,
                cancellationToken);

        if (pendientes > 0)
        {
            throw new ConflictException(
                $"El turno tiene {pendientes} cobro(s) pendiente(s) de confirmar. " +
                "Confírmelos o anúlelos antes de cerrar el turno.");
        }

        var cobrosPosteriores = await DbContext.Cobros
            .AsNoTracking()
            .AnyAsync(
                x => x.TurnoCajaId == turnoId &&
                     x.Activo &&
                     ((CobroEfectos.EstadosConDinero.Contains(x.Estado) && x.FechaHora > fechaArqueo) ||
                      x.FechaHoraAnulacion > fechaArqueo),
                cancellationToken);

        if (cobrosPosteriores)
        {
            throw new ConflictException(
                "Existen cobros posteriores al arqueo (nuevos o anulados). " +
                "Debe realizar un nuevo arqueo antes de cerrar el turno.");
        }

        var devolucionesPosteriores = await DbContext.Set<Clinica.Api.Modules.Cajas.DevolucionCobro.Entity.DevolucionCobro>()
            .AsNoTracking()
            .AnyAsync(
                x => x.TurnoCajaId == turnoId &&
                     (x.FechaHora > fechaArqueo || x.FechaHoraAnulacion > fechaArqueo),
                cancellationToken);

        if (devolucionesPosteriores)
        {
            throw new ConflictException(
                "Existen devoluciones posteriores al arqueo (nuevas o anuladas). " +
                "Debe realizar un nuevo arqueo antes de cerrar el turno.");
        }

        var movimientosPosteriores = await DbContext.MovimientosCaja
            .AsNoTracking()
            .AnyAsync(
                x => x.TurnoCajaId == turnoId &&
                     ((x.Activo && x.FechaHora > fechaArqueo) ||
                      (!x.Activo && x.FechaModificacion > fechaArqueo)),
                cancellationToken);

        if (movimientosPosteriores)
        {
            throw new ConflictException(
                "Existen movimientos de caja posteriores al arqueo (nuevos o anulados). " +
                "Debe realizar un nuevo arqueo antes de cerrar el turno.");
        }
    }
}
