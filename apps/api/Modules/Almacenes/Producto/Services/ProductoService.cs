using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.Producto.Dtos;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Excel;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using CategoriaProductoEntity = Clinica.Api.Modules.Almacenes.CategoriaProducto.Entity.CategoriaProducto;
using MarcaEntity = Clinica.Api.Modules.Almacenes.Marca.Entity.Marca;
using PartidaInventarioMapper = Clinica.Api.Modules.Almacenes.PartidaInventario.Mappers.PartidaInventarioMapper;
using ProductoEntity = Clinica.Api.Modules.Almacenes.Producto.Entity.Producto;
using ProductoMapper = Clinica.Api.Modules.Almacenes.Producto.Mappers.ProductoMapper;
using ProveedorEntity = Clinica.Api.Modules.Compras.Proveedor.Entity.Proveedor;
using UnidadesMedidaEntity = Clinica.Api.Modules.Parametros.UnidadesMedida.Entity.UnidadesMedida;
using Clinica.Api.Modules.Almacenes.PartidaInventario.Dtos;

namespace Clinica.Api.Modules.Almacenes.Producto.Services;

public interface IProductoService
{
    Task<PagedResult<ProductoResponse>> ListarAsync(
        int? categoriaProductoId,
        int? marcaId,
        int? proveedorId,
        int? unidadMedidaId,
        string? categoriaUnidadMedida,
        bool? controlaVencimiento,
        string? search,
        PaginationRequest pagination,
        CancellationToken cancellationToken = default);

    Task<byte[]> ExportarExcelAsync(
        int? categoriaProductoId,
        int? marcaId,
        int? proveedorId,
        int? unidadMedidaId,
        string? categoriaUnidadMedida,
        bool? controlaVencimiento,
        string? search,
        CancellationToken cancellationToken = default);

    Task<ProductoResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<List<PartidaInventarioResponse>> ObtenerPartidasAsync(
        int productoId,
        CancellationToken cancellationToken = default);

    Task<ProductoResponse> CrearAsync(
        CreateProductoRequest request,
        CancellationToken cancellationToken = default);

    Task<ProductoResponse> ActualizarAsync(
        int id,
        UpdateProductoRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<int> EliminarMultiplesAsync(
        IEnumerable<int> ids,
        CancellationToken cancellationToken = default);
}

public sealed class ProductoService(
    AppDbContext dbContext,
    ProductoConsulta consulta,
    ProductoReporteService reporte,
    ProductoEliminacion eliminacion)
    : IProductoService
{
    public Task<PagedResult<ProductoResponse>> ListarAsync(
        int? categoriaProductoId,
        int? marcaId,
        int? proveedorId,
        int? unidadMedidaId,
        string? categoriaUnidadMedida,
        bool? controlaVencimiento,
        string? search,
        PaginationRequest pagination,
        CancellationToken cancellationToken = default)
        => consulta.ListarAsync(
            categoriaProductoId, marcaId, proveedorId, unidadMedidaId,
            categoriaUnidadMedida, controlaVencimiento, search, pagination, cancellationToken);

    public Task<byte[]> ExportarExcelAsync(
        int? categoriaProductoId,
        int? marcaId,
        int? proveedorId,
        int? unidadMedidaId,
        string? categoriaUnidadMedida,
        bool? controlaVencimiento,
        string? search,
        CancellationToken cancellationToken = default)
        => reporte.ExportarExcelAsync(
            categoriaProductoId, marcaId, proveedorId, unidadMedidaId,
            categoriaUnidadMedida, controlaVencimiento, search, cancellationToken);

    public Task<ProductoResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default)
        => consulta.ObtenerAsync(id, cancellationToken);

    public Task<List<PartidaInventarioResponse>> ObtenerPartidasAsync(
        int productoId,
        CancellationToken cancellationToken = default)
        => consulta.ObtenerPartidasAsync(productoId, cancellationToken);

    public async Task<ProductoResponse> CrearAsync(
        CreateProductoRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidarReferenciasAsync(
            request.CategoriaProductoId,
            request.MarcaId,
            request.UnidadMedidaId,
            request.ProveedorId,
            cancellationToken);

        await ValidarCodigoUnicoAsync(
            request.Codigo,
            idExcluido: null,
            cancellationToken);

        await ValidarProductoUnicoPorAtributosAsync(
            request.Nombre,
            request.MarcaId,
            request.UnidadMedidaId,
            request.ProveedorId,
            idExcluido: null,
            cancellationToken);

        var entity = ProductoMapper.ToEntity(request);
        Normalizar(entity, request, esNuevo: true);

        dbContext.Productos.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await ObtenerAsync(entity.Id, cancellationToken);
    }

    public async Task<ProductoResponse> ActualizarAsync(
        int id,
        UpdateProductoRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidarReferenciasAsync(
            request.CategoriaProductoId,
            request.MarcaId,
            request.UnidadMedidaId,
            request.ProveedorId,
            cancellationToken);

        var entity = await dbContext.Productos
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (entity is null || !entity.Activo)
        {
            throw new NotFoundException(nameof(ProductoEntity), id);
        }

        await ValidarCodigoUnicoAsync(
            request.Codigo,
            idExcluido: id,
            cancellationToken);

        await ValidarProductoUnicoPorAtributosAsync(
            request.Nombre,
            request.MarcaId,
            request.UnidadMedidaId,
            request.ProveedorId,
            idExcluido: id,
            cancellationToken);

        if (request.ControlaVencimiento != entity.ControlaVencimiento)
        {
            await ValidarCambioControlVencimientoAsync(id, cancellationToken);
        }

        ProductoMapper.UpdateEntity(request, entity);
        Normalizar(entity, request, esNuevo: false);

        await dbContext.SaveChangesAsync(cancellationToken);

        return await ObtenerAsync(id, cancellationToken);
    }

    public async Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var eliminados = await eliminacion.EliminarAsync([id], cancellationToken);
        if (eliminados == 0)
        {
            throw new NotFoundException(nameof(ProductoEntity), id);
        }
    }

    public async Task<int> EliminarMultiplesAsync(
        IEnumerable<int> ids,
        CancellationToken cancellationToken = default)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
        {
            return 0;
        }

        return await eliminacion.EliminarAsync(idList, cancellationToken);
    }

    /// <summary>
    /// Cambiar si un producto controla vencimiento deja inconsistentes los lotes y movimientos que ya
    /// tiene (lotes sin fecha o fechas que ya no se exigen), por eso solo se permite mientras no tenga ninguno.
    /// </summary>
    private async Task ValidarCambioControlVencimientoAsync(
        int productoId,
        CancellationToken cancellationToken)
    {
        var tieneHistorial =
            await dbContext.PartidasInventario.AnyAsync(x => x.ProductoId == productoId, cancellationToken) ||
            await dbContext.MovimientosInventarioDetalles.AnyAsync(x => x.ProductoId == productoId, cancellationToken);

        if (tieneHistorial)
        {
            throw new ConflictException(
                "No se puede cambiar el control de vencimiento de un producto que ya tiene lotes o movimientos de inventario.");
        }
    }

    private async Task ValidarReferenciasAsync(
        int categoriaProductoId,
        int? marcaId,
        int unidadMedidaId,
        int? proveedorId,
        CancellationToken cancellationToken)
    {
        var existeCategoria = await dbContext.CategoriasProducto
            .AnyAsync(
                x => x.Id == categoriaProductoId && x.Activo,
                cancellationToken);

        if (!existeCategoria)
        {
            throw new NotFoundException(
                nameof(CategoriaProductoEntity),
                categoriaProductoId);
        }

        if (marcaId.HasValue)
        {
            var existeMarca = await dbContext.Marcas
                .AnyAsync(
                    x => x.Id == marcaId.Value && x.Activo,
                    cancellationToken);

            if (!existeMarca)
            {
                throw new NotFoundException(
                    nameof(MarcaEntity),
                    marcaId.Value);
            }
        }

        var existeUnidad = await dbContext.UnidadesMedida
            .AnyAsync(
                x => x.Id == unidadMedidaId && x.Activo,
                cancellationToken);

        if (!existeUnidad)
        {
            throw new NotFoundException(
                nameof(UnidadesMedidaEntity),
                unidadMedidaId);
        }

        if (proveedorId.HasValue)
        {
            var existeProveedor = await dbContext.Proveedores
                .AnyAsync(
                    x => x.Id == proveedorId.Value && x.Activo,
                    cancellationToken);

            if (!existeProveedor)
            {
                throw new NotFoundException(
                    nameof(ProveedorEntity),
                    proveedorId.Value);
            }
        }
    }

    private async Task ValidarCodigoUnicoAsync(
        string codigo,
        int? idExcluido,
        CancellationToken cancellationToken)
    {
        var codigoNormalizado = NormalizarCodigo(codigo);

        var existe = await dbContext.Productos
            .AnyAsync(
                x => x.Codigo == codigoNormalizado &&
                     (!idExcluido.HasValue || x.Id != idExcluido.Value),
                cancellationToken);

        if (existe)
        {
            throw new ConflictException(
                $"Ya existe un producto con el código '{codigoNormalizado}'.");
        }
    }

    private async Task ValidarProductoUnicoPorAtributosAsync(
        string nombre,
        int? marcaId,
        int unidadMedidaId,
        int? proveedorId,
        int? idExcluido,
        CancellationToken cancellationToken)
    {
        var nombreLimpio = nombre?.Trim() ?? string.Empty;
        var nombreNormalizado = string.Join(" ", nombreLimpio.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        var existe = await dbContext.Productos
            .AnyAsync(
                x => x.Activo &&
                     (!idExcluido.HasValue || x.Id != idExcluido.Value) &&
                     x.Nombre.ToLower() == nombreNormalizado.ToLower() &&
                     x.MarcaId == marcaId &&
                     x.UnidadMedidaId == unidadMedidaId &&
                     x.ProveedorId == proveedorId,
                cancellationToken);

        if (existe)
        {
            throw new ConflictException(
                "Ya existe un producto registrado con el mismo nombre, marca, unidad de medida y proveedor.");
        }
    }

    private static void Normalizar(
        ProductoEntity entity,
        ProductoRequest request,
        bool esNuevo)
    {
        entity.Codigo = NormalizarCodigo(request.Codigo);
        entity.Nombre = request.Nombre.Trim();
        entity.Descripcion = Limpiar(request.Descripcion);
        entity.MarcaId = request.MarcaId;
        entity.ProveedorId = request.ProveedorId;

        if (esNuevo)
        {
            entity.ControlaVencimiento = request.ControlaVencimiento;
        }

        if (request.StockMaximo.HasValue &&
            request.StockMinimo > request.StockMaximo.Value)
        {
            throw new BusinessException(
                "El stock mínimo no puede ser mayor que el stock máximo.");
        }
    }

    private static string NormalizarCodigo(string value)
    {
        return value.Trim().ToUpperInvariant();
    }

    private static string? Limpiar(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }
}
