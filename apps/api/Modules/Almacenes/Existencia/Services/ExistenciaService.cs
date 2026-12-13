using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.Existencia.Dtos;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using AlmacenEntity = Clinica.Api.Modules.Almacenes.Almacen.Entity.Almacen;
using ExistenciaEntity = Clinica.Api.Modules.Almacenes.Existencia.Entity.Existencia;
using ExistenciaMapper = Clinica.Api.Modules.Almacenes.Existencia.Mappers.ExistenciaMapper;
using ProductoEntity = Clinica.Api.Modules.Almacenes.Producto.Entity.Producto;

namespace Clinica.Api.Modules.Almacenes.Existencia.Services;

public interface IExistenciaService
{
    Task<PagedResult<ExistenciaResponse>> ListarAsync(
        int? almacenId,
        int? productoId,
        string? search,
        PaginationRequest pagination,
        CancellationToken cancellationToken = default);

    Task<ExistenciaResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<ExistenciaResponse?> ObtenerPorAlmacenYProductoAsync(
        int almacenId,
        int productoId,
        CancellationToken cancellationToken = default);

    Task<ExistenciaResponse> CrearAsync(
        CreateExistenciaRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default);
}


public sealed class ExistenciaService(AppDbContext dbContext) : IExistenciaService
{
    public async Task<PagedResult<ExistenciaResponse>> ListarAsync(
        int? almacenId,
        int? productoId,
        string? search,
        PaginationRequest pagination,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext
            .Existencias
            .AsNoTracking()
            .Where(x => x.Activo);

        if (almacenId.HasValue)
        {
            query = query.Where(x => x.AlmacenId == almacenId.Value);
        }

        if (productoId.HasValue)
        {
            query = query.Where(x => x.ProductoId == productoId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var termino = search.Trim();
            query = query.Where(x =>
                x.Producto.Codigo.Contains(termino) ||
                x.Producto.Nombre.Contains(termino));
        }

        var totalItems = await query.CountAsync(cancellationToken);

        var page = pagination.ValidPage;
        var pageSize = pagination.ValidPageSize;

        var existencias = await query
            .OrderByDescending(x => x.FechaCreacion)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(x => x.Almacen)
            .Include(x => x.Producto)
            .ToListAsync(cancellationToken);

        var items = existencias
            .Select(x => Mapear(
                x,
                x.Almacen?.Nombre,
                x.Producto?.Nombre,
                x.Producto?.Codigo))
            .ToList();

        return new PagedResult<ExistenciaResponse>(
            items,
            page,
            pageSize,
            totalItems);
    }

    public async Task<ExistenciaResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var existencia = await dbContext
            .Existencias
            .AsNoTracking()
            .Include(x => x.Almacen)
            .Include(x => x.Producto)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (existencia is null || !existencia.Activo)
        {
            throw new NotFoundException(nameof(ExistenciaEntity), id);
        }

        return Mapear(
            existencia,
            existencia.Almacen?.Nombre,
            existencia.Producto?.Nombre,
            existencia.Producto?.Codigo);
    }

    public async Task<ExistenciaResponse?> ObtenerPorAlmacenYProductoAsync(
        int almacenId,
        int productoId,
        CancellationToken cancellationToken = default)
    {
        var existencia = await dbContext
            .Existencias
            .AsNoTracking()
            .Include(x => x.Almacen)
            .Include(x => x.Producto)
            .FirstOrDefaultAsync(
                x => x.AlmacenId == almacenId &&
                     x.ProductoId == productoId &&
                     x.Activo,
                cancellationToken);

        if (existencia is null)
        {
            return null;
        }

        return Mapear(
            existencia,
            existencia.Almacen?.Nombre,
            existencia.Producto?.Nombre,
            existencia.Producto?.Codigo);
    }

    public async Task<ExistenciaResponse> CrearAsync(
        CreateExistenciaRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidarReferenciasAsync(
            request.AlmacenId,
            request.ProductoId,
            cancellationToken);

        var existingEntity = await dbContext.Existencias
            .FirstOrDefaultAsync(
                x => x.AlmacenId == request.AlmacenId &&
                     x.ProductoId == request.ProductoId,
                cancellationToken);

        if (existingEntity is not null)
        {
            if (existingEntity.Activo)
            {
                throw new ConflictException(
                    "Ya existe una existencia para esa combinación de almacén y producto.");
            }

            // Se reactiva vacía: el stock solo entra mediante movimientos de inventario.
            existingEntity.Activo = true;
            existingEntity.Cantidad = 0m;
            existingEntity.CantidadReservada = 0m;
            existingEntity.CostoPromedio = 0m;
            await dbContext.SaveChangesAsync(cancellationToken);

            return await ObtenerAsync(existingEntity.Id, cancellationToken);
        }

        var entity = new ExistenciaEntity
        {
            AlmacenId = request.AlmacenId,
            ProductoId = request.ProductoId
        };

        dbContext.Existencias.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await ObtenerAsync(entity.Id, cancellationToken);
    }

    public async Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.Existencias
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (entity is null || !entity.Activo)
        {
            throw new NotFoundException(nameof(ExistenciaEntity), id);
        }

        if (entity.Cantidad > 0 || entity.CantidadReservada > 0)
        {
            throw new ConflictException(
                "No se puede eliminar una existencia que tiene stock disponible o reservado.");
        }

        entity.Activo = false;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task ValidarReferenciasAsync(
        int almacenId,
        int productoId,
        CancellationToken cancellationToken)
    {
        var existeAlmacen = await dbContext.Almacenes
            .AnyAsync(
                x => x.Id == almacenId && x.Activo,
                cancellationToken);

        if (!existeAlmacen)
        {
            throw new NotFoundException(nameof(AlmacenEntity), almacenId);
        }

        var existeProducto = await dbContext.Productos
            .AnyAsync(
                x => x.Id == productoId && x.Activo,
                cancellationToken);

        if (!existeProducto)
        {
            throw new NotFoundException(nameof(ProductoEntity), productoId);
        }
    }

    private static ExistenciaResponse Mapear(
        ExistenciaEntity entity,
        string? nombreAlmacen,
        string? nombreProducto,
        string? codigoProducto)
    {
        var response = ExistenciaMapper.ToResponse(entity);
        return response with
        {
            AlmacenNombre = nombreAlmacen,
            ProductoNombre = nombreProducto,
            ProductoCodigo = codigoProducto,
            CantidadDisponible = entity.CantidadDisponible,
            ValorInventario = entity.ValorInventario
        };
    }
}