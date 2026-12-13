using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.PartidaInventario.Dtos;
using Clinica.Api.Modules.Almacenes.Producto.Dtos;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Excel;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using ProductoEntity = Clinica.Api.Modules.Almacenes.Producto.Entity.Producto;
using ProductoMapper = Clinica.Api.Modules.Almacenes.Producto.Mappers.ProductoMapper;
using ConflictException = Clinica.Api.Shared.Exceptions.ConflictException;

namespace Clinica.Api.Modules.Almacenes.Producto.Services;

/// <summary>Consulta, filtros y mapeo del catálogo de productos.</summary>
public sealed class ProductoConsulta(AppDbContext dbContext)
{
    /// <summary>Consulta base de productos activos con los filtros del listado, compartida con la exportación.</summary>
    internal IQueryable<ProductoEntity> Filtrar(
        int? categoriaProductoId,
        int? marcaId,
        int? proveedorId,
        int? unidadMedidaId,
        string? categoriaUnidadMedida,
        bool? controlaVencimiento,
        string? search)
    {
        var query = dbContext
            .Productos
            .AsNoTracking()
            .Where(x => x.Activo);

        if (categoriaProductoId.HasValue)
        {
            query = query.Where(x => x.CategoriaProductoId == categoriaProductoId.Value);
        }

        if (marcaId.HasValue)
        {
            query = query.Where(x => x.MarcaId == marcaId.Value);
        }

        if (proveedorId.HasValue)
        {
            query = query.Where(x => x.ProveedorId == proveedorId.Value);
        }

        if (unidadMedidaId.HasValue)
        {
            query = query.Where(x => x.UnidadMedidaId == unidadMedidaId.Value);
        }

        if (!string.IsNullOrWhiteSpace(categoriaUnidadMedida))
        {
            var catUm = categoriaUnidadMedida.Trim();
            query = query.Where(x => x.UnidadMedida.Categoria == catUm);
        }

        if (controlaVencimiento.HasValue)
        {
            query = query.Where(x => x.ControlaVencimiento == controlaVencimiento.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var termino = search.Trim();
            query = query.Where(x =>
                x.Codigo.Contains(termino) ||
                x.Nombre.Contains(termino) ||
                (x.Descripcion != null && x.Descripcion.Contains(termino)) ||
                (x.Marca != null && (x.Marca.Nombre.Contains(termino) || x.Marca.Codigo.Contains(termino))) ||
                (x.Proveedor != null && (x.Proveedor.RazonSocial.Contains(termino) || x.Proveedor.Codigo.Contains(termino))));
        }

        return query;
    }

    public async Task<PagedResult<ProductoResponse>> ListarAsync(
        int? categoriaProductoId,
        int? marcaId,
        int? proveedorId,
        int? unidadMedidaId,
        string? categoriaUnidadMedida,
        bool? controlaVencimiento,
        string? search,
        PaginationRequest pagination,
        CancellationToken cancellationToken = default)
    {
        var query = Filtrar(
            categoriaProductoId, marcaId, proveedorId, unidadMedidaId,
            categoriaUnidadMedida, controlaVencimiento, search);

        var totalItems = await query.CountAsync(cancellationToken);

        var page = pagination.ValidPage;
        var pageSize = pagination.ValidPageSize;

        var productos = await query
            .OrderBy(x => x.Nombre)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(x => x.CategoriaProducto)
            .Include(x => x.Marca)
            .Include(x => x.UnidadMedida)
            .Include(x => x.Proveedor)
            .Include(x => x.PartidasInventario.Where(p => p.Activo))
            .ToListAsync(cancellationToken);

        var items = productos
            .Select(x => Mapear(
                x,
                x.CategoriaProducto?.Nombre,
                x.Marca?.Nombre,
                x.Marca?.Codigo,
                x.UnidadMedida?.Nombre,
                x.UnidadMedida?.Simbolo,
                x.UnidadMedida?.Categoria,
                x.Proveedor?.RazonSocial,
                x.Proveedor?.Codigo,
                x.PartidasInventario
                    .Where(p => p.Activo)
                    .OrderByDescending(p => p.FechaCreacion)
                    .Select(p => (decimal?)p.CostoUnitario)
                    .FirstOrDefault()))
            .ToList();

        return new PagedResult<ProductoResponse>(
            items,
            page,
            pageSize,
            totalItems);
    }

    public async Task<ProductoResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var producto = await dbContext
            .Productos
            .AsNoTracking()
            .Include(x => x.CategoriaProducto)
            .Include(x => x.Marca)
            .Include(x => x.UnidadMedida)
            .Include(x => x.Proveedor)
            .Include(x => x.PartidasInventario.Where(p => p.Activo))
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (producto is null || !producto.Activo)
        {
            throw new NotFoundException(nameof(ProductoEntity), id);
        }

        return Mapear(
            producto,
            producto.CategoriaProducto?.Nombre,
            producto.Marca?.Nombre,
            producto.Marca?.Codigo,
            producto.UnidadMedida?.Nombre,
            producto.UnidadMedida?.Simbolo,
            producto.UnidadMedida?.Categoria,
            producto.Proveedor?.RazonSocial,
            producto.Proveedor?.Codigo,
            producto.PartidasInventario
                .Where(p => p.Activo)
                .OrderByDescending(p => p.FechaCreacion)
                .Select(p => (decimal?)p.CostoUnitario)
                .FirstOrDefault());
    }

    public async Task<List<PartidaInventarioResponse>> ObtenerPartidasAsync(
        int productoId,
        CancellationToken cancellationToken = default)
    {
        var productoExiste = await dbContext
            .Productos
            .AnyAsync(x => x.Id == productoId && x.Activo, cancellationToken);

        if (!productoExiste)
        {
            throw new NotFoundException(nameof(ProductoEntity), productoId);
        }

        var partidas = await dbContext
            .PartidasInventario
            .AsNoTracking()
            .Where(x => x.ProductoId == productoId && x.Activo)
            .OrderByDescending(x => x.FechaCreacion)
            .Include(x => x.Producto)
            .ToListAsync(cancellationToken);

        return partidas
            .Select(x => new PartidaInventarioResponse
            {
                Id = x.Id,
                ProductoId = x.ProductoId,
                ProductoNombre = x.Producto?.Nombre,
                ProductoCodigo = x.Producto?.Codigo,
                NumeroPartida = x.NumeroPartida,
                FechaVencimiento = x.FechaVencimiento,
                CostoUnitario = x.CostoUnitario,
                Activo = x.Activo,
                FechaCreacion = x.FechaCreacion,
                FechaModificacion = x.FechaModificacion,
                CreadoPor = x.CreadoPor,
                ModificadoPor = x.ModificadoPor
            })
            .ToList();
    }

    internal static ProductoResponse Mapear(
        ProductoEntity entity,
        string? nombreCategoria,
        string? nombreMarca,
        string? codigoMarca,
        string? nombreUnidad,
        string? simboloUnidad,
        string? categoriaUnidad,
        string? razonSocialProveedor,
        string? codigoProveedor,
        decimal? ultimoCostoUnitario = null)
    {
        var response = ProductoMapper.ToResponse(entity);
        return response with
        {
            CategoriaProductoNombre = nombreCategoria,
            MarcaId = entity.MarcaId,
            MarcaNombre = nombreMarca,
            MarcaCodigo = codigoMarca,
            UnidadMedidaNombre = nombreUnidad,
            UnidadMedidaSimbolo = simboloUnidad,
            UnidadMedidaCategoria = categoriaUnidad,
            ProveedorId = entity.ProveedorId,
            ProveedorRazonSocial = razonSocialProveedor,
            ProveedorCodigo = codigoProveedor,
            UltimoCostoUnitario = ultimoCostoUnitario
        };
    }
}
