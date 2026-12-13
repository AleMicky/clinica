using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.InventarioFisico.Dtos;
using Clinica.Api.Modules.Almacenes.InventarioFisico.Enums;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Enums;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Enums;
using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using AlmacenEntity = Clinica.Api.Modules.Almacenes.Almacen.Entity.Almacen;
using ExistenciaEntity = Clinica.Api.Modules.Almacenes.Existencia.Entity.Existencia;
using InventarioFisicoDetalleEntity = Clinica.Api.Modules.Almacenes.InventarioFisico.Entity.InventarioFisicoDetalle;
using InventarioFisicoEntity = Clinica.Api.Modules.Almacenes.InventarioFisico.Entity.InventarioFisico;
using InventarioFisicoMapper = Clinica.Api.Modules.Almacenes.InventarioFisico.Mappers.InventarioFisicoMapper;
using MovimientoDetalleEntity = Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity.MovimientoInventarioDetalle;
using MovimientoEntity = Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity.MovimientoInventario;
using ProductoEntity = Clinica.Api.Modules.Almacenes.Producto.Entity.Producto;
using TipoMovimientoInventarioEntity =
    Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Entity.TipoMovimientoInventario;

namespace Clinica.Api.Modules.Almacenes.InventarioFisico.Services;

public interface IInventarioFisicoService
{
    Task<PagedResult<InventarioFisicoResponse>> ListarAsync(
        int? almacenId,
        EstadoInventarioFisico? estado,
        string? search,
        PaginationRequest pagination,
        CancellationToken cancellationToken = default);

    Task<InventarioFisicoResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<InventarioFisicoResponse> CrearAsync(
        CreateInventarioFisicoRequest request,
        CancellationToken cancellationToken = default);

    Task<InventarioFisicoResponse> ActualizarAsync(
        int id,
        UpdateInventarioFisicoRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<InventarioFisicoResponse> IniciarConteoAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<InventarioFisicoResponse> RegistrarConteoAsync(
        int id,
        RegistrarConteoInventarioFisicoRequest request,
        CancellationToken cancellationToken = default);

    Task<InventarioFisicoResponse> CerrarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<InventarioFisicoResponse> AnularAsync(
        int id,
        AnularInventarioFisicoRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class InventarioFisicoService(
    AppDbContext dbContext,
    ICorrelativoService correlativoService,
    InventarioFisicoConsulta consulta,
    InventarioFisicoAjuste ajuste
)
    : IInventarioFisicoService
{
    public Task<PagedResult<InventarioFisicoResponse>> ListarAsync(
        int? almacenId,
        EstadoInventarioFisico? estado,
        string? search,
        PaginationRequest pagination,
        CancellationToken cancellationToken = default)
        => consulta.ListarAsync(almacenId, estado, search, pagination, cancellationToken);

    public Task<InventarioFisicoResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default)
        => consulta.ObtenerAsync(id, cancellationToken);

    public async Task<InventarioFisicoResponse> CrearAsync(
        CreateInventarioFisicoRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Detalles.Count == 0)
        {
            throw new BusinessException(
                "El inventario físico debe tener al menos un detalle.");
        }

        await ValidarEncabezadoAsync(request.AlmacenId, cancellationToken);

        await ValidarDetallesAsync(request.Detalles, cancellationToken);

        var correlativo = await correlativoService.GenerarAsync(new GenerarCorrelativoRequest
        {
            Codigo = "FIS",
            Gestion = DateTime.Now.Year,
            Prefijo = "FIS",
            Longitud = 6
        }, cancellationToken);

        var entity = InventarioFisicoMapper.ToEntity(request);
        entity.Numero = correlativo.NumeroFormateado;
        NormalizarEncabezado(entity, request);

        dbContext.InventariosFisicos.Add(entity);

        foreach (var detalle in request.Detalles)
        {
            entity.Detalles.Add(CrearDetalle(detalle));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return await ObtenerAsync(entity.Id, cancellationToken);
    }

    public async Task<InventarioFisicoResponse> ActualizarAsync(int id, UpdateInventarioFisicoRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Detalles.Count == 0)
        {
            throw new BusinessException(
                "El inventario físico debe tener al menos un detalle.");
        }

        var entity = await dbContext.InventariosFisicos
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

        if (entity is null)
        {
            throw new NotFoundException(nameof(InventarioFisicoEntity), id);
        }

        if (entity.Estado != EstadoInventarioFisico.Borrador)
        {
            throw new ConflictException(
                "No se puede editar un inventario físico que no esté en estado Borrador.");
        }

        await ValidarEncabezadoAsync(
            request.AlmacenId,
            cancellationToken);

        await ValidarDetallesAsync(request.Detalles, cancellationToken);

        entity.AlmacenId = request.AlmacenId;
        entity.FechaInicio = request.FechaInicio;
        entity.Observacion = Limpiar(request.Observacion);

        ReemplazarDetalles(entity, request.Detalles);

        await dbContext.SaveChangesAsync(cancellationToken);

        return await ObtenerAsync(id, cancellationToken);
    }

    public async Task EliminarAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.InventariosFisicos
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

        if (entity is null)
        {
            throw new NotFoundException(nameof(InventarioFisicoEntity), id);
        }

        if (entity.Estado != EstadoInventarioFisico.Borrador)
        {
            throw new ConflictException(
                "No se puede eliminar un inventario físico que no esté en estado Borrador. Anúlalo en su lugar.");
        }

        entity.Activo = false;
        foreach (var detalle in entity.Detalles)
        {
            detalle.Activo = false;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<InventarioFisicoResponse> IniciarConteoAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await consulta.ObtenerCabeceraAsync(id, cancellationToken);

        if (entity.Estado != EstadoInventarioFisico.Borrador)
        {
            throw new ConflictException($"No se puede iniciar el conteo de un inventario en estado {entity.Estado}.");
        }

        entity.Estado = EstadoInventarioFisico.EnConteo;
        await dbContext.SaveChangesAsync(cancellationToken);
        return await ObtenerAsync(id, cancellationToken);
    }

    public async Task<InventarioFisicoResponse> RegistrarConteoAsync(
        int id,
        RegistrarConteoInventarioFisicoRequest request,
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.InventariosFisicos
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

        if (entity is null)
        {
            throw new NotFoundException(nameof(InventarioFisicoEntity), id);
        }

        if (entity.Estado != EstadoInventarioFisico.EnConteo)
        {
            throw new ConflictException($"No se puede registrar el conteo de un inventario en estado {entity.Estado}.");
        }

        var detallesActivos = entity.Detalles
            .Where(x => x.Activo)
            .ToDictionary(x => x.Id);

        foreach (var item in request.Conteo)
        {
            if (!detallesActivos.TryGetValue(item.DetalleId, out var detalle))
            {
                throw new NotFoundException(nameof(InventarioFisicoDetalleEntity), item.DetalleId);
            }

            detalle.CantidadContada = item.CantidadContada;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return await ObtenerAsync(id, cancellationToken);
    }

    public async Task<InventarioFisicoResponse> CerrarAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        // El bloqueo transaccional comienza antes de leer el estado y el stock.
        var ownsTransaction = dbContext.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await dbContext.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken)
            : null;

        var entity = await dbContext.InventariosFisicos
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

        if (entity is null)
        {
            throw new NotFoundException(nameof(InventarioFisicoEntity), id);
        }

        if (entity.Estado == EstadoInventarioFisico.Cerrado)
        {
            throw new ConflictException("El inventario físico ya está cerrado.");
        }

        if (entity.Estado == EstadoInventarioFisico.Anulado)
        {
            throw new ConflictException("No se puede cerrar un inventario físico anulado.");
        }

        var detallesActivos = entity.Detalles
            .Where(x => x.Activo)
            .ToList();

        if (detallesActivos.Any(x => !x.CantidadContada.HasValue))
        {
            throw new BusinessException(
                "Todos los detalles del inventario deben tener una cantidad contada antes de cerrar.");
        }

        var (movimientoPositivoId, movimientoNegativoId) =
            await ajuste.AplicarCierreAsync(entity, detallesActivos, cancellationToken);

        entity.MovimientoAjustePositivoId = movimientoPositivoId;
        entity.MovimientoAjusteNegativoId = movimientoNegativoId;
        entity.Estado = EstadoInventarioFisico.Cerrado;
        entity.FechaCierre = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return await ObtenerAsync(id, cancellationToken);
    }

    public async Task<InventarioFisicoResponse> AnularAsync(
        int id,
        AnularInventarioFisicoRequest request,
        CancellationToken cancellationToken = default)
    {
        var entity = await consulta.ObtenerCabeceraAsync(id, cancellationToken);

        if (entity.Estado == EstadoInventarioFisico.Anulado)
        {
            throw new ConflictException("El inventario físico ya está anulado.");
        }

        if (entity.Estado == EstadoInventarioFisico.Cerrado)
        {
            throw new ConflictException("No se puede anular un inventario físico cerrado.");
        }

        entity.Estado = EstadoInventarioFisico.Anulado;
        entity.Observacion = request.MotivoAnulacion.Trim();

        await dbContext.SaveChangesAsync(cancellationToken);

        return await ObtenerAsync(id, cancellationToken);
    }

    private async Task ValidarEncabezadoAsync(
        int almacenId,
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
    }

    private async Task ValidarDetallesAsync(
        IReadOnlyCollection<InventarioFisicoDetalleRequest> detalles,
        CancellationToken cancellationToken)
    {
        var productoIds = detalles.Select(x => x.ProductoId).Distinct().ToList();

        var productosActivos = await dbContext.Productos
            .Where(x => productoIds.Contains(x.Id) && x.Activo)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        var productosVistos = new HashSet<int>();

        foreach (var detalle in detalles)
        {
            if (detalle.CantidadSistema < 0)
            {
                throw new BusinessException(
                    "La cantidad del sistema de cada detalle no puede ser negativa.");
            }

            if (detalle.CantidadContada.HasValue && detalle.CantidadContada.Value < 0)
            {
                throw new BusinessException(
                    "La cantidad contada de cada detalle no puede ser negativa.");
            }

            if (!productosActivos.Contains(detalle.ProductoId))
            {
                throw new NotFoundException(nameof(ProductoEntity), detalle.ProductoId);
            }

            if (!productosVistos.Add(detalle.ProductoId))
            {
                throw new ConflictException(
                    $"El producto {detalle.ProductoId} se repite en el inventario. Agrupa los detalles por producto.");
            }
        }
    }

    private static InventarioFisicoDetalleEntity CrearDetalle(InventarioFisicoDetalleRequest request)
    {
        return new InventarioFisicoDetalleEntity
        {
            ProductoId = request.ProductoId,
            CantidadSistema = request.CantidadSistema,
            CantidadContada = request.CantidadContada
        };
    }

    private static void ReemplazarDetalles(
        InventarioFisicoEntity entity,
        IReadOnlyCollection<InventarioFisicoDetalleRequest> detalles)
    {
        foreach (var existing in entity.Detalles.Where(x => x.Activo))
        {
            existing.Activo = false;
        }

        foreach (var detalle in detalles)
        {
            entity.Detalles.Add(CrearDetalle(detalle));
        }
    }

    private static void NormalizarEncabezado(
        InventarioFisicoEntity entity,
        InventarioFisicoRequest request)
    {
        entity.Observacion = Limpiar(request.Observacion);
    }


    private static string? Limpiar(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }
}