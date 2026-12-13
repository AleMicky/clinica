using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.InventarioFisico.Dtos;
using Clinica.Api.Modules.Almacenes.InventarioFisico.Enums;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using InventarioFisicoDetalleEntity = Clinica.Api.Modules.Almacenes.InventarioFisico.Entity.InventarioFisicoDetalle;
using InventarioFisicoEntity = Clinica.Api.Modules.Almacenes.InventarioFisico.Entity.InventarioFisico;
using InventarioFisicoMapper = Clinica.Api.Modules.Almacenes.InventarioFisico.Mappers.InventarioFisicoMapper;

namespace Clinica.Api.Modules.Almacenes.InventarioFisico.Services;

/// <summary>Consulta y mapeo de inventarios físicos.</summary>
public sealed class InventarioFisicoConsulta(AppDbContext dbContext)
{
    public async Task<PagedResult<InventarioFisicoResponse>> ListarAsync(
        int? almacenId,
        EstadoInventarioFisico? estado,
        string? search,
        PaginationRequest pagination,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext
            .InventariosFisicos
            .AsNoTracking()
            .Where(x => x.Activo);

        if (almacenId.HasValue)
        {
            query = query.Where(x => x.AlmacenId == almacenId.Value);
        }

        if (estado.HasValue)
        {
            query = query.Where(x => x.Estado == estado.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var termino = search.Trim();
            query = query.Where(x =>
                x.Numero.Contains(termino) ||
                (x.Observacion != null && x.Observacion.Contains(termino)));
        }

        var totalItems = await query.CountAsync(cancellationToken);

        var page = pagination.ValidPage;
        var pageSize = pagination.ValidPageSize;

        var inventarios = await query
            .OrderByDescending(x => x.FechaInicio)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(x => x.Almacen)
            .ToListAsync(cancellationToken);

        var items = inventarios
            .Select(x => Mapear(
                x,
                x.Almacen?.Nombre,
                detalles: null))
            .ToList();

        return new PagedResult<InventarioFisicoResponse>(
            items,
            page,
            pageSize,
            totalItems);
    }

    public async Task<InventarioFisicoResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext
            .InventariosFisicos
            .AsNoTracking()
            .Include(x => x.Almacen)
            .Include(x => x.Detalles)
            .ThenInclude(d => d.Producto)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (entity is null || !entity.Activo)
        {
            throw new NotFoundException(nameof(InventarioFisicoEntity), id);
        }

        return Mapear(
            entity,
            entity.Almacen?.Nombre,
            entity.Detalles);
    }

    public async Task<InventarioFisicoEntity> ObtenerCabeceraAsync(int id, CancellationToken cancellationToken)
    {
        var entity = await dbContext.InventariosFisicos
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

        if (entity is null)
        {
            throw new NotFoundException(nameof(InventarioFisicoEntity), id);
        }

        return entity;
    }

    internal static InventarioFisicoResponse Mapear(InventarioFisicoEntity entity, string? nombreAlmacen,
        ICollection<InventarioFisicoDetalleEntity>? detalles)
    {
        var response = InventarioFisicoMapper.ToResponse(entity);
        return response with
        {
            AlmacenNombre = nombreAlmacen,
            Detalles = (detalles ?? [])
            .Where(x => x.Activo)
            .Select(x => MapearDetalle(x))
            .ToList()
        };
    }

    internal static InventarioFisicoDetalleResponse MapearDetalle(
        InventarioFisicoDetalleEntity entity)
    {
        var response = InventarioFisicoMapper.ToResponse(entity);
        return response with
        {
            ProductoNombre = entity.Producto?.Nombre,
            Diferencia = entity.Diferencia
        };
    }
}
