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
using ExistenciaEntity = Clinica.Api.Modules.Almacenes.Existencia.Entity.Existencia;
using ExistenciaPartidaEntity = Clinica.Api.Modules.Almacenes.ExistenciaPartida.Entity.ExistenciaPartida;
using MovimientoPartidaEntity = Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity.MovimientoInventarioPartida;
using ProductoEntity = Clinica.Api.Modules.Almacenes.Producto.Entity.Producto;
using TipoMovimientoEntity = Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Entity.TipoMovimientoInventario;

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
    IExistenciaService existenciaService,
    IExistenciaMovimientoService existenciaMovimientoService,
    ICorrelativoService correlativoService
) : IMovimientoInventarioService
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

    /// <summary>
    /// Revierte una entrada: descuenta la cantidad de cada partida que creó y recalcula el
    /// costo promedio quitando el aporte de esta entrada. Falla si el saldo ya fue consumido
    /// o reservado, en lugar de dejar la partida y el total de la existencia descuadrados.
    /// </summary>
    private async Task RevertirEntradaAsync(
        ExistenciaEntity existencia,
        MovimientoDetalleEntity detalle,
        List<MovimientoPartidaEntity> trazas,
        CancellationToken cancellationToken)
    {
        if (existencia.CantidadDisponible < detalle.Cantidad)
        {
            throw new BusinessException(
                $"No se puede anular la entrada del producto {detalle.ProductoId}: el stock disponible ({existencia.CantidadDisponible}) es menor a la cantidad a revertir ({detalle.Cantidad}).");
        }

        var destinos = trazas.Select(x => (x.PartidaInventarioId, x.Cantidad)).ToList();
        if (destinos.Count == 0)
        {
            // Movimientos confirmados antes de existir la trazabilidad: la partida se
            // identifica por el código que generó la confirmación.
            var codigo = $"MOVDET-{detalle.Id:D10}";
            var partidaId = await dbContext.PartidasInventario
                .Where(p => p.ProductoId == detalle.ProductoId && p.NumeroPartida == codigo)
                .Select(p => (int?)p.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (partidaId.HasValue) destinos.Add((partidaId.Value, detalle.Cantidad));
        }

        foreach (var (partidaId, cantidad) in destinos)
        {
            var saldo = await ObtenerSaldoPartidaAsync(existencia.Id, partidaId, cancellationToken);
            if (saldo is null || !saldo.Activo || saldo.CantidadDisponible < cantidad)
            {
                throw new BusinessException(
                    $"No se puede anular la entrada del producto {detalle.ProductoId}: la partida {partidaId} ya no tiene {cantidad} disponibles.");
            }

            saldo.Cantidad -= cantidad;
        }

        // El PMP se calculó con esta entrada; se retira su aporte al valor del inventario.
        var cantidadRestante = existencia.Cantidad - detalle.Cantidad;
        var valorRestante = existencia.Cantidad * existencia.CostoPromedio
                            - detalle.Cantidad * (detalle.CostoUnitario ?? 0m);
        existencia.CostoPromedio = cantidadRestante > 0m
            ? Math.Max(0m, valorRestante) / cantidadRestante
            : 0m;
        existencia.Cantidad = cantidadRestante;
    }

    /// <summary>
    /// Revierte una salida: devuelve a cada partida exactamente lo que se le descontó al
    /// confirmar (según la trazabilidad) y recalcula el costo promedio con el costo de salida.
    /// </summary>
    private async Task RevertirSalidaAsync(
        ExistenciaEntity existencia,
        MovimientoDetalleEntity detalle,
        List<MovimientoPartidaEntity> trazas,
        CancellationToken cancellationToken)
    {
        var devoluciones = trazas.Select(x => (x.PartidaInventarioId, x.Cantidad)).ToList();
        if (devoluciones.Count == 0)
        {
            // Movimientos confirmados antes de existir la trazabilidad: no se sabe de qué
            // partidas salió, así que se repone a la primera partida activa (comportamiento previo).
            var partidaId = await dbContext.ExistenciasPartidas
                .Where(ep => ep.ExistenciaId == existencia.Id && ep.Activo)
                .OrderBy(ep => ep.Id)
                .Select(ep => (int?)ep.PartidaInventarioId)
                .FirstOrDefaultAsync(cancellationToken);
            if (partidaId.HasValue) devoluciones.Add((partidaId.Value, detalle.Cantidad));
        }

        foreach (var (partidaId, cantidad) in devoluciones)
        {
            var saldo = await ObtenerSaldoPartidaAsync(existencia.Id, partidaId, cancellationToken);
            if (saldo is null)
            {
                saldo = new ExistenciaPartidaEntity
                {
                    ExistenciaId = existencia.Id,
                    PartidaInventarioId = partidaId
                };
                dbContext.ExistenciasPartidas.Add(saldo);
            }
            else if (!saldo.Activo)
            {
                saldo.Activo = true;
                saldo.Cantidad = 0m;
                saldo.CantidadReservada = 0m;
            }

            saldo.Cantidad += cantidad;
        }

        // La salida se valoró al PMP vigente; al reponerla se promedia con ese costo.
        var costoSalida = detalle.CostoUnitario ?? existencia.CostoPromedio;
        var cantidadNueva = existencia.Cantidad + detalle.Cantidad;
        existencia.CostoPromedio = cantidadNueva > 0m
            ? (existencia.Cantidad * existencia.CostoPromedio + detalle.Cantidad * costoSalida) / cantidadNueva
            : 0m;
        existencia.Cantidad = cantidadNueva;
    }

    // Busca primero entre los saldos ya rastreados: dos detalles del mismo producto en un
    // movimiento comparten saldo y uno recién creado todavía no existe en la base.
    private async Task<ExistenciaPartidaEntity?> ObtenerSaldoPartidaAsync(
        int existenciaId, int partidaId, CancellationToken cancellationToken)
    {
        return dbContext.ExistenciasPartidas.Local.FirstOrDefault(
                   x => x.ExistenciaId == existenciaId && x.PartidaInventarioId == partidaId)
               ?? await dbContext.ExistenciasPartidas.FirstOrDefaultAsync(
                   x => x.ExistenciaId == existenciaId && x.PartidaInventarioId == partidaId,
                   cancellationToken);
    }

    private static bool EsMovimientoIntegrado(MovimientoEntity entity)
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

    public async Task<MovimientoInventarioResponse> CrearAsync(CreateMovimientoInventarioRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Detalles.Count == 0)
        {
            throw new BusinessException("El movimiento de inventario debe tener al menos un detalle.");
        }

        var correlativo = await CorrelativoAsync("MOV", "MOV", cancellationToken);

        var naturaleza = await ValidarEncabezadoAsync(
            request.TipoMovimientoInventarioId,
            request.AlmacenId,
            idExcluido: null,
            cancellationToken
        );
        await ValidarLoteVencimientoAsync(naturaleza, request.Detalles, cancellationToken);

        await ValidarDetallesAsync(request.Detalles, cancellationToken);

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

        await ValidarDetallesAsync(request.Detalles, cancellationToken);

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

        if (EsMovimientoIntegrado(entity))
        {
            throw new ConflictException("No se puede editar un movimiento integrado desde otro sistema o módulo.");
        }

        var naturaleza = await ValidarEncabezadoAsync(
            request.TipoMovimientoInventarioId,
            request.AlmacenId,
            idExcluido: id,
            cancellationToken);
        await ValidarLoteVencimientoAsync(naturaleza, request.Detalles, cancellationToken);

        await ValidarDetallesAsync(request.Detalles, cancellationToken);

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
                await RevertirEntradaAsync(existencia, detalle, trazasDetalle, cancellationToken);
            else
                await RevertirSalidaAsync(existencia, detalle, trazasDetalle, cancellationToken);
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


    private async Task<NaturalezaMovimiento> ValidarEncabezadoAsync(
        int tipoMovimientoInventarioId,
        int almacenId,
        int? idExcluido,
        CancellationToken cancellationToken)
    {
        var naturaleza = await dbContext.TiposMovimientoInventario
            .Where(x => x.Id == tipoMovimientoInventarioId && x.Activo)
            .Select(x => (NaturalezaMovimiento?)x.Naturaleza)
            .FirstOrDefaultAsync(cancellationToken);

        if (naturaleza is null)
        {
            throw new NotFoundException(nameof(TipoMovimientoEntity), tipoMovimientoInventarioId);
        }

        var existeAlmacen = await dbContext.Almacenes
            .AnyAsync(
                x => x.Id == almacenId && x.Activo,
                cancellationToken);

        if (!existeAlmacen)
        {
            throw new NotFoundException(nameof(AlmacenEntity), almacenId);
        }

        return naturaleza.Value;
    }

    /// <summary>
    /// Lote y vencimiento solo existen en entradas. En un producto que controla vencimiento
    /// la entrada manual debe traer la fecha: sin ella FEFO y las alertas no pueden funcionar.
    /// </summary>
    private async Task ValidarLoteVencimientoAsync(
        NaturalezaMovimiento naturaleza,
        IReadOnlyCollection<MovimientoInventarioDetalleRequest> detalles,
        CancellationToken cancellationToken)
    {
        if (naturaleza != NaturalezaMovimiento.Entrada)
        {
            if (detalles.Any(d => !string.IsNullOrWhiteSpace(d.NumeroLote) || d.FechaVencimiento.HasValue))
                throw new BusinessException("El lote y el vencimiento solo aplican a movimientos de entrada.");
            return;
        }

        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var productoIds = detalles.Select(d => d.ProductoId).Distinct().ToList();
        var controlan = await dbContext.Productos
            .Where(p => productoIds.Contains(p.Id) && p.ControlaVencimiento)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        foreach (var detalle in detalles)
        {
            if (detalle.FechaVencimiento is { } vencimiento && vencimiento < hoy)
                throw new BusinessException("No se puede ingresar mercadería ya vencida.");

            if (controlan.Contains(detalle.ProductoId) && !detalle.FechaVencimiento.HasValue)
                throw new BusinessException(
                    "El producto controla vencimiento: indica la fecha de vencimiento de la entrada.");
        }
    }

    private async Task ValidarDetallesAsync(IReadOnlyCollection<MovimientoInventarioDetalleRequest> detalles,
        CancellationToken cancellationToken)
    {
        var productoIds = detalles.Select(x => x.ProductoId).Distinct().ToList();

        var productosActivos = await dbContext.Productos
            .Where(x => productoIds.Contains(x.Id) && x.Activo)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        foreach (var detalle in detalles)
        {
            if (detalle.Cantidad <= 0)
            {
                throw new BusinessException("La cantidad de cada detalle debe ser mayor que cero.");
            }

            if (!productosActivos.Contains(detalle.ProductoId))
            {
                throw new NotFoundException(nameof(ProductoEntity), detalle.ProductoId);
            }

            if (detalle.CostoUnitario.HasValue && detalle.CostoUnitario.Value < 0)
            {
                throw new BusinessException("El costo unitario no puede ser negativo.");
            }
        }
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