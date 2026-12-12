using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Shared.Abstractions;
using Microsoft.EntityFrameworkCore;
using CobroEntity = Clinica.Api.Modules.Cajas.Cobro.Entity.Cobro;

namespace Clinica.Api.Modules.Cajas.Cobro.Services;

/// <summary>
/// Consulta base de cobros: relaciones, visibilidad según el usuario (un cajero solo ve los cobros de sus
/// turnos), filtros y orden. Compartida por el listado y los reportes.
/// </summary>
public sealed class CobroConsulta(AppDbContext dbContext, ICurrentUserService currentUserService)
{
    public IQueryable<CobroEntity> ConRelaciones()
    {
        return dbContext.Set<CobroEntity>()
            .Include(x => x.TurnoCaja)
            .ThenInclude(x => x.Caja)
            .Include(x => x.TurnoCaja)
            .ThenInclude(x => x.Empleado)
            .ThenInclude(x => x.Persona)
            .Include(x => x.VentaPagador)
            .ThenInclude(x => x.Venta)
            .ThenInclude(x => x.Paciente)
            .ThenInclude(x => x.Persona)
            .Include(x => x.VentaPagador)
            .ThenInclude(x => x.Convenio)
            .Include(x => x.Detalles)
            .ThenInclude(x => x.MetodoPago)
            .Include(x => x.Detalles)
            .ThenInclude(x => x.Moneda)
            .Include(x => x.Detalles)
            .ThenInclude(x => x.CuentaBancaria);
    }

    /// <summary>
    /// Aplica visibilidad por usuario y filtros. Devuelve <c>null</c> cuando el usuario no es administrador
    /// y no tiene un empleado asociado (no puede ver ningún cobro).
    /// </summary>
    public async Task<IQueryable<CobroEntity>?> FiltrarAsync(
        IQueryable<CobroEntity> query,
        EstadoCobro? estado,
        DateOnly? fechaDesde,
        DateOnly? fechaHasta,
        string? search,
        CancellationToken cancellationToken)
    {
        var usuarioId = currentUserService.UserId;

        if (usuarioId is null)
            throw new UnauthorizedAccessException();

        if (!currentUserService.IsAdministradorCaja)
        {
            var empleadoId = await dbContext.Users
                .Where(x => x.Id == usuarioId.Value)
                .Join(
                    dbContext.Empleados,
                    usuario => usuario.PersonaId,
                    empleado => empleado.PersonaId,
                    (_, empleado) => empleado.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (empleadoId == 0)
                return null;

            query = query.Where(x => x.TurnoCaja.EmpleadoId == empleadoId);
        }

        if (estado.HasValue)
        {
            query = query.Where(x => x.Estado == estado.Value);
        }

        if (fechaDesde.HasValue)
        {
            var desde = fechaDesde.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(x => x.FechaHora >= desde);
        }

        if (fechaHasta.HasValue)
        {
            var hasta = fechaHasta.Value.ToDateTime(TimeOnly.MaxValue);
            query = query.Where(x => x.FechaHora <= hasta);
        }

        var normalizada = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        return AplicarBusqueda(query, normalizada);
    }

    // ============================================================
    // ORDER
    // ============================================================

    public static IQueryable<CobroEntity> Ordenar(
        IQueryable<CobroEntity> query)
    {
        return query
            .OrderByDescending(x => x.FechaHora)
            .ThenByDescending(x => x.Id);
    }

    // ============================================================
    // SEARCH
    // ============================================================

    private static IQueryable<CobroEntity> AplicarBusqueda(
        IQueryable<CobroEntity> query,
        string? search)
    {
        if (search is null)
            return query;

        return query.Where(x =>
            x.Numero.Contains(search) ||
            (
                x.VentaPagador != null &&
                x.VentaPagador.Venta != null &&
                x.VentaPagador.Venta.Numero.Contains(search)
            ) ||
            (
                x.VentaPagador != null &&
                x.VentaPagador.Venta != null &&
                x.VentaPagador.Venta.Paciente != null &&
                x.VentaPagador.Venta.Paciente.Persona != null &&
                (
                    x.VentaPagador.Venta.Paciente.Persona.Nombres
                        .Contains(search) ||
                    x.VentaPagador.Venta.Paciente.Persona
                        .ApellidoPaterno.Contains(search) ||
                    (
                        x.VentaPagador.Venta.Paciente.Persona
                            .ApellidoMaterno != null &&
                        x.VentaPagador.Venta.Paciente.Persona
                            .ApellidoMaterno.Contains(search)
                    ) ||
                    x.VentaPagador.Venta.Paciente.Persona
                        .NumeroDocumento.Contains(search)
                )
            ) ||
            (
                x.VentaPagador != null &&
                x.VentaPagador.Convenio != null &&
                x.VentaPagador.Convenio.Nombre.Contains(search)
            )
        );
    }
}
