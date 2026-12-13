using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.Existencia.Services;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Enums;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Enums;
using Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Enums;
using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using AlmacenEntity = Clinica.Api.Modules.Almacenes.Almacen.Entity.Almacen;
using MovimientoDetalleEntity = Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity.MovimientoInventarioDetalle;
using MovimientoEntity = Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity.MovimientoInventario;
using MovimientoMapper = Clinica.Api.Modules.Almacenes.MovimientoInventario.Mappers.MovimientoInventarioMapper;

namespace Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;

public interface IMovimientoInventarioService
{
    Task<PagedResult<MovimientoInventarioResponse>> ListarAsync(
        int? tipoMovimientoInventarioId,
        int? almacenId,
        string? search,
        PaginationRequest pagination,
        CancellationToken cancellationToken = default);

    Task<MovimientoInventarioResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<MovimientoInventarioResponse> CrearAsync(
        CreateMovimientoInventarioRequest request,
        CancellationToken cancellationToken = default);

    Task<MovimientoInventarioResponse> ActualizarAsync(
        int id,
        UpdateMovimientoInventarioRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<MovimientoInventarioResponse> ConfirmarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<MovimientoInventarioResponse> AnularAsync(
        int id,
        AnularMovimientoInventarioRequest request,
        CancellationToken cancellationToken = default);

    Task GenerarMovimientoSalidaTransferenciaAsync(
        int transferenciaId,
        CancellationToken cancellationToken = default);

    Task GenerarMovimientoEntradaTransferenciaAsync(
        int transferenciaId,
        CancellationToken cancellationToken = default);

    Task<MovimientoInventarioResponse> CrearIntegracionAsync(MovimientoInventarioIntegracionRequest request,
        bool confirmar = false,
        CancellationToken cancellationToken = default);
}

public sealed class MovimientoInventarioService(
    AppDbContext dbContext,
    IExistenciaMovimientoService existenciaMovimientoService,
    ICorrelativoService correlativoService,
    MovimientoInventarioConsulta consulta,
    MovimientoInventarioValidacion validacion,
    MovimientoInventarioReversion reversion
) : IMovimientoInventarioService
{

    // Busca primero entre los saldos ya rastreados: dos detalles del mismo producto en un
    // movimiento comparten saldo y uno recién creado todavía no existe en la base.
    public Task<PagedResult<MovimientoInventarioResponse>> ListarAsync(int? tipoMovimientoInventarioId,
        int? almacenId, string? search, PaginationRequest pagination, CancellationToken cancellationToken = default)
        => consulta.ListarAsync(tipoMovimientoInventarioId, almacenId, search, pagination, cancellationToken);

    public Task<MovimientoInventarioResponse> ObtenerAsync(int id, CancellationToken cancellationToken = default)
        => consulta.ObtenerAsync(id, cancellationToken);

    public async Task<MovimientoInventarioResponse> CrearAsync(CreateMovimientoInventarioRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Detalles.Count == 0)
        {
            throw new BusinessException("El movimiento de inventario debe tener al menos un detalle.");
        }

        var correlativo = await CorrelativoAsync("MOV", "MOV", cancellationToken);

        var naturaleza = await validacion.ValidarEncabezadoAsync(
            request.TipoMovimientoInventarioId,
            request.AlmacenId,
            idExcluido: null,
            cancellationToken
        );
        await validacion.ValidarLoteVencimientoAsync(naturaleza, request.Detalles, cancellationToken);

        await validacion.ValidarDetallesAsync(request.Detalles, cancellationToken);

        var entity = MovimientoMapper.ToEntity(request);
        NormalizarEncabezado(entity, request);
        entity.Numero = correlativo;
        entity.EsIntegrado = false;
        dbContext.MovimientosInventario.Add(entity);

        foreach (var detalle in request.Detalles)
        {
            entity.Detalles.Add(CrearDetalle(detalle));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return await ObtenerAsync(entity.Id, cancellationToken);
    }

    public async Task<MovimientoInventarioResponse> CrearIntegracionAsync(
        MovimientoInventarioIntegracionRequest request,
        bool confirmar = false,
        CancellationToken cancellationToken = default
    )
    {
        if (request.Detalles.Count == 0)
        {
            throw new BusinessException(
                "El movimiento de inventario debe tener al menos un detalle.");
        }

        var correlativo = await CorrelativoAsync(
            "MOV",
            "MOV",
            cancellationToken);

        var tipoMovimiento = await dbContext.TiposMovimientoInventario
                                 .FirstOrDefaultAsync(
                                     x => x.Codigo == request.TipoMovimiento && x.Activo,
                                     cancellationToken)
                             ?? throw new BusinessException(
                                 $"No existe el tipo de movimiento {request.TipoMovimiento}.");

        var existeAlmacen = await dbContext.Almacenes
            .AnyAsync(
                x => x.Id == request.AlmacenId && x.Activo,
                cancellationToken);

        if (!existeAlmacen)
        {
            throw new NotFoundException(nameof(AlmacenEntity), request.AlmacenId);
        }

        await validacion.ValidarDetallesAsync(request.Detalles, cancellationToken);

        var entity = MovimientoMapper.ToEntity(request);
        entity.Numero = correlativo;
        entity.FechaMovimiento = request.Fecha;
        entity.Observacion = Limpiar(request.Observacion);
        entity.ReferenciaTipo = Limpiar(request.TipoReferencia) ?? "INTEGRACION";
        entity.ReferenciaId = request.ReferenciaId;
        entity.TipoMovimientoInventarioId = tipoMovimiento.Id;
        entity.EsIntegrado = true;

        dbContext.MovimientosInventario.Add(entity);

        foreach (var detalle in request.Detalles)
        {
            entity.Detalles.Add(CrearDetalle(detalle));
        }

        // Se guarda en la base de datos (por defecto queda en estado Borrador)
        await dbContext.SaveChangesAsync(cancellationToken);

        if (confirmar)
        {
            return await ConfirmarAsync(entity.Id, cancellationToken);
        }

        return await ObtenerAsync(entity.Id, cancellationToken);
    }

    public async Task<MovimientoInventarioResponse> ActualizarAsync(int id, UpdateMovimientoInventarioRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Detalles.Count == 0)
        {
            throw new BusinessException("El movimiento de inventario debe tener al menos un detalle.");
        }

        var entity = await dbContext.MovimientosInventario
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

        if (entity is null)
        {
            throw new NotFoundException(nameof(MovimientoEntity), id);
        }

        if (entity.Estado != EstadoMovimientoInventario.Borrador)
        {
            throw new ConflictException("No se puede editar un movimiento que no esté en estado Borrador.");
        }

        if (MovimientoInventarioConsulta.EsMovimientoIntegrado(entity))
        {
            throw new ConflictException("No se puede editar un movimiento integrado desde otro sistema o módulo.");
        }

        var naturaleza = await validacion.ValidarEncabezadoAsync(
            request.TipoMovimientoInventarioId,
            request.AlmacenId,
            idExcluido: id,
            cancellationToken);
        await validacion.ValidarLoteVencimientoAsync(naturaleza, request.Detalles, cancellationToken);

        await validacion.ValidarDetallesAsync(request.Detalles, cancellationToken);

        entity.TipoMovimientoInventarioId = request.TipoMovimientoInventarioId;
        entity.AlmacenId = request.AlmacenId;
        entity.FechaMovimiento = request.FechaMovimiento;
        entity.ReferenciaTipo = Limpiar(request.ReferenciaTipo);
        entity.ReferenciaId = request.ReferenciaId;
        entity.Observacion = Limpiar(request.Observacion);
        ReemplazarDetalles(entity, request.Detalles);

        await dbContext.SaveChangesAsync(cancellationToken);
        return await ObtenerAsync(id, cancellationToken);
    }

    public async Task EliminarAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.MovimientosInventario
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

        if (entity is null)
        {
            throw new NotFoundException(nameof(MovimientoEntity), id);
        }

        if (entity.Estado != EstadoMovimientoInventario.Borrador)
        {
            throw new ConflictException(
                "No se puede eliminar un movimiento que no esté en estado Borrador. Anúlalo en su lugar.");
        }

        entity.Activo = false;
        foreach (var detalle in entity.Detalles)
        {
            detalle.Activo = false;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<MovimientoInventarioResponse> ConfirmarAsync(
        int id, CancellationToken cancellationToken = default)
    {
        // El bloqueo transaccional debe comenzar ANTES de consultar el estado.
        var ownsTransaction = dbContext.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await dbContext.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken)
            : null;

        var entity = await dbContext.MovimientosInventario
            .Include(x => x.TipoMovimientoInventario)
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken)
            ?? throw new NotFoundException(nameof(MovimientoEntity), id);

        if (entity.Estado != EstadoMovimientoInventario.Borrador)
            throw new ConflictException("Solo se puede confirmar un movimiento en borrador.");

        if (entity.TipoMovimientoInventario is null)
            throw new BusinessException("El tipo de movimiento no existe.");

        var detalles = entity.Detalles.Where(x => x.Activo)
            .OrderBy(x => x.ProductoId).ThenBy(x => x.Id).ToList();

        if (detalles.Count == 0)
            throw new BusinessException("El movimiento no tiene detalles activos.");

        await existenciaMovimientoService.PrecargarAsync(
            entity.AlmacenId, detalles.Select(x => x.ProductoId).Distinct().ToList(), cancellationToken);

        foreach (var detalle in detalles)
        {
            if (detalle.Cantidad <= 0)
                throw new BusinessException("La cantidad debe ser positiva.");

            switch (entity.TipoMovimientoInventario.Naturaleza)
            {
                case NaturalezaMovimiento.Entrada:
                    await existenciaMovimientoService.ConfirmarEntradaAsync(
                        entity.AlmacenId, detalle, cancellationToken);
                    break;
                case NaturalezaMovimiento.Salida:
                    await existenciaMovimientoService.ConfirmarSalidaAsync(
                        entity.AlmacenId, detalle, cancellationToken);
                    break;
                default:
                    throw new BusinessException("Naturaleza de movimiento no soportada.");
            }
        }

        entity.Estado = EstadoMovimientoInventario.Confirmado;
        entity.FechaConfirmacion = DateTime.UtcNow;
        entity.FechaAnulacion = null;
        entity.MotivoAnulacion = null;
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        return await ObtenerAsync(id, cancellationToken);
    }

    public async Task<MovimientoInventarioResponse> AnularAsync(
        int id, AnularMovimientoInventarioRequest request,
        CancellationToken cancellationToken = default)
    {
        var ownsTransaction = dbContext.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction
            ? await dbContext.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken)
            : null;

        var entity = await dbContext.MovimientosInventario
            .Include(x => x.TipoMovimientoInventario)
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken)
            ?? throw new NotFoundException(nameof(MovimientoEntity), id);

        if (entity.Estado == EstadoMovimientoInventario.Anulado)
            throw new ConflictException("El movimiento ya se encuentra anulado.");

        if (entity.Estado != EstadoMovimientoInventario.Confirmado)
            throw new ConflictException("Solo se pueden anular movimientos que hayan sido confirmados previamente.");

        if (entity.TipoMovimientoInventario is null)
            throw new BusinessException("El tipo de movimiento no existe.");

        var detalles = entity.Detalles.Where(x => x.Activo).ToList();
        var detalleIds = detalles.Select(x => x.Id).ToList();
        var trazas = await dbContext.MovimientosInventarioPartidas
            .Where(x => x.Activo && detalleIds.Contains(x.MovimientoInventarioDetalleId))
            .ToListAsync(cancellationToken);

        var esEntrada = entity.TipoMovimientoInventario.Naturaleza == NaturalezaMovimiento.Entrada;

        await existenciaMovimientoService.PrecargarAsync(
            entity.AlmacenId, detalles.Select(x => x.ProductoId).Distinct().ToList(), cancellationToken);

        foreach (var detalle in detalles)
        {
            var existencia = dbContext.Existencias.Local.FirstOrDefault(
                x => x.AlmacenId == entity.AlmacenId && x.ProductoId == detalle.ProductoId && x.Activo);

            if (existencia is null)
            {
                throw new BusinessException($"No existe registro de existencia para el producto {detalle.ProductoId}.");
            }

            var trazasDetalle = trazas.Where(x => x.MovimientoInventarioDetalleId == detalle.Id).ToList();

            if (esEntrada)
                await reversion.RevertirEntradaAsync(existencia, detalle, trazasDetalle, cancellationToken);
            else
                await reversion.RevertirSalidaAsync(existencia, detalle, trazasDetalle, cancellationToken);
        }

        entity.Estado = EstadoMovimientoInventario.Anulado;
        entity.FechaAnulacion = DateTime.UtcNow;
        entity.MotivoAnulacion = Limpiar(request.MotivoAnulacion);

        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return await ObtenerAsync(id, cancellationToken);
    }

    public async Task GenerarMovimientoSalidaTransferenciaAsync(
        int transferenciaId, CancellationToken cancellationToken = default)
    {
        var transferencia = await dbContext.TransferenciasAlmacen
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(x => x.Id == transferenciaId && x.Activo, cancellationToken);

        if (transferencia is null)
        {
            throw new NotFoundException("TransferenciaAlmacen", transferenciaId);
        }

        var detallesDespachados = transferencia.Detalles
            .Where(d => d.Activo && d.CantidadDespachada > 0)
            .ToList();

        if (detallesDespachados.Count == 0)
        {
            throw new BusinessException("La transferencia no tiene detalles con cantidad despachada válida.");
        }

        var detallesMovimiento = detallesDespachados.Select(d => new MovimientoInventarioDetalleRequest
        {
            ProductoId = d.ProductoId,
            Cantidad = d.CantidadDespachada
        }).ToList();

        var requestIntegracion = new MovimientoInventarioIntegracionRequest
        {
            TipoMovimiento = "TRANSFERENCIA_SALIDA",
            AlmacenId = transferencia.AlmacenOrigenId,
            Fecha = transferencia.FechaDespacho ?? DateTime.UtcNow,
            TipoReferencia = "TRANSFERENCIA_ALMACEN",
            ReferenciaId = transferencia.Id,
            Observacion = $"Despacho por transferencia {transferencia.Numero}",
            Detalles = detallesMovimiento
        };

        await CrearIntegracionAsync(requestIntegracion, confirmar: true, cancellationToken);
    }

    public async Task GenerarMovimientoEntradaTransferenciaAsync(
        int transferenciaId, CancellationToken cancellationToken = default)
    {
        var transferencia = await dbContext.TransferenciasAlmacen
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(x => x.Id == transferenciaId && x.Activo, cancellationToken);

        if (transferencia is null)
        {
            throw new NotFoundException("TransferenciaAlmacen", transferenciaId);
        }

        var detallesRecibidos = transferencia.Detalles
            .Where(d => d.Activo && d.CantidadRecibida > 0)
            .ToList();

        if (detallesRecibidos.Count == 0)
        {
            throw new BusinessException("La transferencia no tiene detalles con cantidad recibida válida.");
        }

        var productoIds = detallesRecibidos.Select(d => d.ProductoId).Distinct().ToList();
        var costosOrigen = await dbContext.Existencias
            .Where(x => x.AlmacenId == transferencia.AlmacenOrigenId && productoIds.Contains(x.ProductoId))
            .ToDictionaryAsync(x => x.ProductoId, x => x.CostoPromedio, cancellationToken);

        var detallesMovimiento = detallesRecibidos.Select(d =>
        {
            decimal costo = costosOrigen.TryGetValue(d.ProductoId, out var c) ? c : 0m;
            return new MovimientoInventarioDetalleRequest
            {
                ProductoId = d.ProductoId,
                Cantidad = d.CantidadRecibida,
                CostoUnitario = costo
            };
        }).ToList();

        var requestIntegracion = new MovimientoInventarioIntegracionRequest
        {
            TipoMovimiento = "TRANSFERENCIA_ENTRADA",
            AlmacenId = transferencia.AlmacenDestinoId,
            Fecha = transferencia.FechaRecepcion ?? DateTime.UtcNow,
            TipoReferencia = "TRANSFERENCIA_ALMACEN",
            ReferenciaId = transferencia.Id,
            Observacion = $"Recepción por transferencia {transferencia.Numero}",
            Detalles = detallesMovimiento
        };

        await CrearIntegracionAsync(requestIntegracion, confirmar: true, cancellationToken);
    }

    private async Task<string> CorrelativoAsync(string codigo, string prefijo, CancellationToken cancellationToken)
    {
        var correlativo = await correlativoService.GenerarAsync(new GenerarCorrelativoRequest
        {
            Codigo = codigo,
            Gestion = DateTime.Now.Year,
            Prefijo = prefijo,
            Longitud = 6
        }, cancellationToken);

        return correlativo.NumeroFormateado;
    }


    private static MovimientoDetalleEntity CrearDetalle(MovimientoInventarioDetalleRequest request)
    {
        return new MovimientoDetalleEntity
        {
            ProductoId = request.ProductoId,
            Cantidad = request.Cantidad,
            CostoUnitario = request.CostoUnitario,
            PartidaInventarioId = request.PartidaInventarioId,
            NumeroLote = Limpiar(request.NumeroLote),
            FechaVencimiento = request.FechaVencimiento
        };
    }

    private static void ReemplazarDetalles(
        MovimientoEntity entity,
        IReadOnlyCollection<MovimientoInventarioDetalleRequest> detalles)
    {
        var incoming = detalles.ToList();

        foreach (var existing in entity.Detalles.Where(x => x.Activo))
        {
            existing.Activo = false;
        }

        foreach (var detalle in incoming)
        {
            entity.Detalles.Add(CrearDetalle(detalle));
        }
    }

    private static void NormalizarEncabezado(MovimientoEntity entity, MovimientoInventarioRequest request)
    {
        entity.ReferenciaTipo = Limpiar(request.ReferenciaTipo);
        entity.Observacion = Limpiar(request.Observacion);
    }

    private static string? Limpiar(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}