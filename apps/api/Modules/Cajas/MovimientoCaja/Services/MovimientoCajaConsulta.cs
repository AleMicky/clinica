using Clinica.Api.Data;
using Clinica.Api.Shared.Abstractions;
using Microsoft.EntityFrameworkCore;
using MovimientoCajaEntity =
    Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.MovimientoCaja;

namespace Clinica.Api.Modules.Cajas.MovimientoCaja.Services;

/// <summary>Filtros comunes del listado, las métricas y la exportación de movimientos de caja.</summary>
public sealed record MovimientoCajaFiltro(
    string? Search,
    int? TurnoCajaId,
    string? Naturaleza,
    DateOnly? FechaDesde,
    DateOnly? FechaHasta,
    bool? SoloPropio);

/// <summary>
/// Consulta base de movimientos de caja: relaciones, visibilidad según el usuario (un cajero solo ve
/// los movimientos de sus turnos), filtros y orden. Compartida por el listado y los reportes.
/// </summary>
public sealed class MovimientoCajaConsulta(AppDbContext dbContext, ICurrentUserService currentUserService)
{
    public bool EsAdministrador() =>
        currentUserService.IsAdministradorCaja;

    public async Task<int?> ObtenerEmpleadoActualIdAsync(CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is null)
            return null;

        var empleadoId = await (
            from u in dbContext.Users.AsNoTracking()
            where u.Id == currentUserService.UserId.Value && u.PersonaId != null
            join e in dbContext.Empleados.AsNoTracking()
                on u.PersonaId equals e.PersonaId
            where e.Activo
            select (int?)e.Id
        ).FirstOrDefaultAsync(cancellationToken);

        return empleadoId;
    }

    public IQueryable<MovimientoCajaEntity> ConRelaciones()
    {
        return dbContext.Set<MovimientoCajaEntity>()
            .Include(x => x.TurnoCaja)
                .ThenInclude(x => x.Caja)
            .Include(x => x.TurnoCaja)
                .ThenInclude(x => x.Empleado)
                .ThenInclude(x => x.Persona)
            .Include(x => x.TipoMovimientoCaja)
            .Include(x => x.ConceptoMovimientoCaja)
            .Include(x => x.Moneda);
    }

    /// <summary>Aplica visibilidad por usuario y los filtros. Sin empleado asociado, el resultado queda vacío.</summary>
    public async Task<IQueryable<MovimientoCajaEntity>> FiltrarAsync(
        IQueryable<MovimientoCajaEntity> query,
        MovimientoCajaFiltro filtro,
        CancellationToken cancellationToken)
    {
        if (!EsAdministrador() || filtro.SoloPropio == true)
        {
            var empleadoId = await ObtenerEmpleadoActualIdAsync(cancellationToken);
            query = empleadoId is null
                ? query.Where(x => false)
                : query.Where(x => x.TurnoCaja.EmpleadoId == empleadoId.Value);
        }

        if (filtro.TurnoCajaId.HasValue)
        {
            query = query.Where(x => x.TurnoCajaId == filtro.TurnoCajaId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filtro.Naturaleza) &&
            !filtro.Naturaleza.Equals("TODOS", StringComparison.OrdinalIgnoreCase))
        {
            var natUpper = filtro.Naturaleza.Trim().ToUpperInvariant();
            query = query.Where(x =>
                x.NaturalezaAplicada == natUpper ||
                (x.TipoMovimientoCaja != null && x.TipoMovimientoCaja.Naturaleza == natUpper));
        }

        if (filtro.FechaDesde.HasValue)
        {
            var desde = filtro.FechaDesde.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(x => x.FechaHora >= desde);
        }

        if (filtro.FechaHasta.HasValue)
        {
            var hasta = filtro.FechaHasta.Value.ToDateTime(TimeOnly.MaxValue);
            query = query.Where(x => x.FechaHora <= hasta);
        }

        var search = string.IsNullOrWhiteSpace(filtro.Search) ? null : filtro.Search.Trim();

        return AplicarBusqueda(query, search);
    }

    // ============================================================
    // ORDER
    // ============================================================

    public static IQueryable<MovimientoCajaEntity> Ordenar(
        IQueryable<MovimientoCajaEntity> query)
    {
        return query
            .OrderByDescending(x => x.FechaHora)
            .ThenByDescending(x => x.Id);
    }

    // ============================================================
    // SEARCH
    // ============================================================

    private static IQueryable<MovimientoCajaEntity> AplicarBusqueda(
        IQueryable<MovimientoCajaEntity> query,
        string? search)
    {
        if (search is null)
            return query;

        return query.Where(x =>
            x.TipoMovimientoCaja.Nombre.Contains(search) ||
            x.TipoMovimientoCaja.Codigo.Contains(search) ||
            x.ConceptoMovimientoCaja.Nombre.Contains(search) ||
            x.ConceptoMovimientoCaja.Codigo.Contains(search) ||
            (
                x.Referencia != null &&
                x.Referencia.Contains(search)
            ) ||
            (
                x.Observacion != null &&
                x.Observacion.Contains(search)
            ) ||
            x.TurnoCaja.Caja.Codigo.Contains(search) ||
            x.TurnoCaja.Caja.Nombre.Contains(search) ||
            x.Moneda.Codigo.Contains(search) ||
            x.Moneda.Nombre.Contains(search));
    }
}
