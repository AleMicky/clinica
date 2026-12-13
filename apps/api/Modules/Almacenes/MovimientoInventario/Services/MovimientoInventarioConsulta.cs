using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using MovimientoDetalleEntity = Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity.MovimientoInventarioDetalle;
using MovimientoEntity = Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity.MovimientoInventario;
using MovimientoMapper = Clinica.Api.Modules.Almacenes.MovimientoInventario.Mappers.MovimientoInventarioMapper;

namespace Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;

/// <summary>Consulta y mapeo de movimientos de inventario.</summary>
public sealed class MovimientoInventarioConsulta(AppDbContext dbContext)
{
    internal static readonly HashSet<string> ReferenciasIntegradas = new(StringComparer.OrdinalIgnoreCase)
    {
        "DEVOLUCION_PROVEEDOR",
        "RECEPCION_COMPRA",
        "CONSUMO_INTERNO",
        "TRANSFERENCIA_ALMACEN",
        "BAJA_INVENTARIO",
        "AJUSTE_INVENTARIO",
        "DISPENSACION",
        "INVENTARIO_FISICO",
        "InventarioFisico",
        "INTEGRACION",
        "CIRUGIA",
        "QUIROFANO"
    };


    internal static bool EsMovimientoIntegrado(MovimientoEntity entity)
    {
        return entity.EsIntegrado
            || (!string.IsNullOrWhiteSpace(entity.ReferenciaTipo)
                && ReferenciasIntegradas.Contains(entity.ReferenciaTipo.Trim()));
    }

    public async Task<PagedResult<MovimientoInventarioResponse>> ListarAsync(int? tipoMovimientoInventarioId,
        int? almacenId, string? search, PaginationRequest pagination, CancellationToken cancellationToken = default)
    {
        var query = dbContext
            .MovimientosInventario
            .AsNoTracking()
            .Where(x => x.Activo);

        if (tipoMovimientoInventarioId.HasValue)
        {
            query = query.Where(x => x.TipoMovimientoInventarioId == tipoMovimientoInventarioId.Value);
        }

        if (almacenId.HasValue)
        {
            query = query.Where(x => x.AlmacenId == almacenId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var termino = search.Trim();
            query = query.Where(x =>
                x.Numero.Contains(termino) ||
                (x.ReferenciaTipo != null && x.ReferenciaTipo.Contains(termino)) ||
                (x.Observacion != null && x.Observacion.Contains(termino)));
        }

        var totalItems = await query.CountAsync(cancellationToken);

        var page = pagination.ValidPage;
        var pageSize = pagination.ValidPageSize;

        var movimientos = await query
            .OrderByDescending(x => x.FechaMovimiento)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(x => x.TipoMovimientoInventario)
            .Include(x => x.Almacen)
            .Include(x => x.Detalles)
            .ThenInclude(d => d.Producto)
            .ToListAsync(cancellationToken);

        var items = movimientos
            .Select(x => Mapear(
                x,
                x.TipoMovimientoInventario?.Nombre,
                x.Almacen?.Nombre,
                x.Detalles))
            .ToList();

        return new PagedResult<MovimientoInventarioResponse>(
            items,
            page,
            pageSize,
            totalItems);
    }

    public async Task<MovimientoInventarioResponse> ObtenerAsync(int id, CancellationToken cancellationToken = default)
    {
        var movimiento = await dbContext
            .MovimientosInventario
            .AsNoTracking()
            .Include(x => x.TipoMovimientoInventario)
            .Include(x => x.Almacen)
            .Include(x => x.Detalles)
            .ThenInclude(d => d.Producto)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (movimiento is null || !movimiento.Activo)
        {
            throw new NotFoundException(nameof(MovimientoEntity), id);
        }

        return Mapear(
            movimiento,
            movimiento.TipoMovimientoInventario?.Nombre,
            movimiento.Almacen?.Nombre,
            movimiento.Detalles);
    }

    private static MovimientoInventarioResponse Mapear(MovimientoEntity entity, string? nombreTipo,
        string? nombreAlmacen, ICollection<MovimientoDetalleEntity>? detalles)
    {
        var response = MovimientoMapper.ToResponse(entity);
        return response with
        {
            TipoMovimientoNombre = nombreTipo,
            AlmacenNombre = nombreAlmacen,
            EsIntegrado = EsMovimientoIntegrado(entity),
            Detalles =
            [
                .. (detalles ?? [])
                .Where(x => x.Activo)
                .Select(MapearDetalle)
            ]
        };
    }

    private static MovimientoInventarioDetalleResponse MapearDetalle(MovimientoDetalleEntity entity)
    {
        var response = MovimientoMapper.ToResponse(entity);
        return response with
        {
            ProductoNombre = entity.Producto?.Nombre
        };
    }
}
