using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Dtos;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Enums;
using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using AlmacenEntity = Clinica.Api.Modules.Almacenes.Almacen.Entity.Almacen;
using ProductoEntity = Clinica.Api.Modules.Almacenes.Producto.Entity.Producto;
using TransferenciaDetalleEntity =
    Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Entity.TransferenciaAlmacenDetalle;
using TransferenciaEntity = Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Entity.TransferenciaAlmacen;
using TransferenciaMapper = Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Mappers.TransferenciaAlmacenMapper;

namespace Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Services;

public interface ITransferenciaAlmacenService
{
    Task<PagedResult<TransferenciaAlmacenResponse>> ListarAsync(
        int? almacenOrigenId,
        int? almacenDestinoId,
        EstadoTransferenciaAlmacen? estado,
        string? search,
        PaginationRequest pagination,
        CancellationToken cancellationToken = default);

    Task<TransferenciaAlmacenResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<TransferenciaAlmacenResponse> CrearAsync(
        CreateTransferenciaAlmacenRequest request,
        CancellationToken cancellationToken = default);

    Task<TransferenciaAlmacenResponse> ActualizarAsync(
        int id,
        UpdateTransferenciaAlmacenRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<TransferenciaAlmacenResponse> SolicitarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<TransferenciaAlmacenResponse> AprobarAsync(
        int id,
        AprobarTransferenciaAlmacenRequest request,
        CancellationToken cancellationToken = default);

    Task<TransferenciaAlmacenResponse> DespacharAsync(
        int id,
        DespacharTransferenciaAlmacenRequest request,
        CancellationToken cancellationToken = default);

    Task<TransferenciaAlmacenResponse> RecibirAsync(
        int id,
        RecibirTransferenciaAlmacenRequest request,
        CancellationToken cancellationToken = default);

    Task<TransferenciaAlmacenResponse> CancelarAsync(
        int id,
        CancelarTransferenciaAlmacenRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class TransferenciaAlmacenService(
    AppDbContext dbContext,
    ICurrentUserService currentUserService,
    ICorrelativoService correlativoService,
    IMovimientoInventarioService movimientoInventarioService,
    TransferenciaAlmacenConsulta consulta,
    TransferenciaAlmacenValidacion validacion)
    : ITransferenciaAlmacenService
{
    public Task<PagedResult<TransferenciaAlmacenResponse>> ListarAsync(
        int? almacenOrigenId,
        int? almacenDestinoId,
        EstadoTransferenciaAlmacen? estado,
        string? search,
        PaginationRequest pagination,
        CancellationToken cancellationToken = default)
        => consulta.ListarAsync(almacenOrigenId, almacenDestinoId, estado, search, pagination, cancellationToken);

    public Task<TransferenciaAlmacenResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default)
        => consulta.ObtenerAsync(id, cancellationToken);

    public async Task<TransferenciaAlmacenResponse> CrearAsync(
        CreateTransferenciaAlmacenRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Detalles.Count == 0)
        {
            throw new BusinessException("La transferencia debe tener al menos un detalle.");
        }

        await validacion.ValidarEncabezadoAsync(
            request.AlmacenOrigenId,
            request.AlmacenDestinoId,
            idExcluido: null,
            cancellationToken);

        await validacion.ValidarDetallesAsync(request.Detalles, cancellationToken);
        
        var correlativo = await correlativoService.GenerarAsync(new GenerarCorrelativoRequest
        {
            Codigo = "TRA",
            Gestion = DateTime.Now.Year,
            Prefijo = "TRA",
            Longitud = 6
        }, cancellationToken);
        

        var entity = TransferenciaMapper.ToEntity(request);
        entity.Numero = correlativo.NumeroFormateado;
        NormalizarEncabezado(entity, request);

        dbContext.TransferenciasAlmacen.Add(entity);

        foreach (var detalle in request.Detalles)
        {
            entity.Detalles.Add(CrearDetalle(detalle));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return await ObtenerAsync(entity.Id, cancellationToken);
    }

    public async Task<TransferenciaAlmacenResponse> ActualizarAsync(
        int id,
        UpdateTransferenciaAlmacenRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Detalles.Count == 0)
        {
            throw new BusinessException("La transferencia debe tener al menos un detalle.");
        }

        var entity = await dbContext.TransferenciasAlmacen
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

        if (entity is null)
        {
            throw new NotFoundException(nameof(TransferenciaEntity), id);
        }

        if (entity.Estado != EstadoTransferenciaAlmacen.Borrador)
        {
            throw new ConflictException("No se puede editar una transferencia que no esté en estado Borrador.");
        }

        await validacion.ValidarEncabezadoAsync(
            request.AlmacenOrigenId,
            request.AlmacenDestinoId,
            idExcluido: id,
            cancellationToken);

        await validacion.ValidarDetallesAsync(request.Detalles, cancellationToken);

        entity.AlmacenOrigenId = request.AlmacenOrigenId;
        entity.AlmacenDestinoId = request.AlmacenDestinoId;
        entity.FechaSolicitud = request.FechaSolicitud;
        entity.Observacion = Limpiar(request.Observacion);

        ReemplazarDetalles(entity, request.Detalles);

        await dbContext.SaveChangesAsync(cancellationToken);

        return await ObtenerAsync(id, cancellationToken);
    }

    public async Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.TransferenciasAlmacen
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

        if (entity is null)
        {
            throw new NotFoundException(nameof(TransferenciaEntity), id);
        }

        if (entity.Estado != EstadoTransferenciaAlmacen.Borrador)
        {
            throw new ConflictException("No se puede eliminar una transferencia que no esté en estado Borrador. Cancélala en su lugar.");
        }

        entity.Activo = false;
        foreach (var detalle in entity.Detalles)
        {
            detalle.Activo = false;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<TransferenciaAlmacenResponse> SolicitarAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await consulta.ObtenerCabeceraAsync(id, cancellationToken);

        if (entity.Estado != EstadoTransferenciaAlmacen.Borrador)
        {
            throw new ConflictException(
                $"No se puede solicitar una transferencia en estado {entity.Estado}.");
        }

        entity.Estado = EstadoTransferenciaAlmacen.Solicitada;
        entity.SolicitadoPorId = ObtenerUsuarioActual();
        entity.FechaSolicitud = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        return await ObtenerAsync(id, cancellationToken);
    }

    public async Task<TransferenciaAlmacenResponse> AprobarAsync(
        int id,
        AprobarTransferenciaAlmacenRequest request,
        CancellationToken cancellationToken = default)
    {
        var entity = await consulta.ObtenerCabeceraConDetallesAsync(id, cancellationToken);

        if (entity.Estado != EstadoTransferenciaAlmacen.Solicitada)
        {
            throw new ConflictException(
                $"No se puede aprobar una transferencia en estado {entity.Estado}.");
        }

        TransferenciaAlmacenValidacion.AplicarCantidades(entity, request.Cantidades, EstadoTransferenciaAlmacen.Aprobada);

        entity.Estado = EstadoTransferenciaAlmacen.Aprobada;
        entity.AprobadoPorId = ObtenerUsuarioActual();
        entity.FechaAprobacion = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        return await ObtenerAsync(id, cancellationToken);
    }

    public async Task<TransferenciaAlmacenResponse> DespacharAsync(
        int id,
        DespacharTransferenciaAlmacenRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var entity = await consulta.ObtenerCabeceraConDetallesAsync(id, cancellationToken);

        if (entity.Estado != EstadoTransferenciaAlmacen.Aprobada)
        {
            throw new ConflictException(
                $"No se puede despachar una transferencia en estado {entity.Estado}.");
        }

        TransferenciaAlmacenValidacion.AplicarCantidades(entity, request.Cantidades, EstadoTransferenciaAlmacen.Despachada);

        entity.Estado = EstadoTransferenciaAlmacen.Despachada;
        entity.DespachadoPorId = ObtenerUsuarioActual();
        entity.FechaDespacho = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);
        await movimientoInventarioService
            .GenerarMovimientoSalidaTransferenciaAsync(
                entity.Id,
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return await ObtenerAsync(id, cancellationToken);
    }

    public async Task<TransferenciaAlmacenResponse> RecibirAsync(
        int id,
        RecibirTransferenciaAlmacenRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var entity = await consulta.ObtenerCabeceraConDetallesAsync(id, cancellationToken);

        if (entity.Estado != EstadoTransferenciaAlmacen.Despachada)
        {
            throw new ConflictException(
                $"No se puede recibir una transferencia en estado {entity.Estado}.");
        }

        TransferenciaAlmacenValidacion.AplicarCantidades(entity, request.Cantidades, EstadoTransferenciaAlmacen.Recibida);

        entity.Estado = EstadoTransferenciaAlmacen.Recibida;
        entity.RecibidoPorId = ObtenerUsuarioActual();
        entity.FechaRecepcion = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        await movimientoInventarioService
            .GenerarMovimientoEntradaTransferenciaAsync(
                entity.Id,
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return await ObtenerAsync(id, cancellationToken);
    }

    public async Task<TransferenciaAlmacenResponse> CancelarAsync(
        int id,
        CancelarTransferenciaAlmacenRequest request,
        CancellationToken cancellationToken = default)
    {
        var entity = await consulta.ObtenerCabeceraAsync(id, cancellationToken);

        if (entity.Estado == EstadoTransferenciaAlmacen.Recibida ||
            entity.Estado == EstadoTransferenciaAlmacen.Cancelada)
        {
            throw new ConflictException(
                $"No se puede cancelar una transferencia en estado {entity.Estado}.");
        }

        entity.Estado = EstadoTransferenciaAlmacen.Cancelada;
        entity.Observacion = request.MotivoCancelacion.Trim();

        await dbContext.SaveChangesAsync(cancellationToken);

        return await ObtenerAsync(id, cancellationToken);
    }

    private static TransferenciaDetalleEntity CrearDetalle(
        TransferenciaAlmacenDetalleRequest request)
    {
        return new TransferenciaDetalleEntity
        {
            ProductoId = request.ProductoId,
            CantidadSolicitada = request.CantidadSolicitada
        };
    }

    private static void ReemplazarDetalles(
        TransferenciaEntity entity,
        IReadOnlyCollection<TransferenciaAlmacenDetalleRequest> detalles)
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
        TransferenciaEntity entity,
        TransferenciaAlmacenRequest request)
    {
        entity.Observacion = Limpiar(request.Observacion);
    }
    
    private int? ObtenerUsuarioActual()
    {
        var userId = currentUserService.UserId;

        if (userId is null)
        {
            throw new UnauthorizedAccessException();
        }

        return userId;
    }

    private static string? Limpiar(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }
}