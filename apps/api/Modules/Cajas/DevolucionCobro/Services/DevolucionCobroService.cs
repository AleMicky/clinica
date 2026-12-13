using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Services;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.Cobro.Services;
using Clinica.Api.Modules.Cajas.DevolucionCobro.Dtos;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Services;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Data;
using CobroEntity = Clinica.Api.Modules.Cajas.Cobro.Entity.Cobro;
using DevolucionCobroEntity = Clinica.Api.Modules.Cajas.DevolucionCobro.Entity.DevolucionCobro;
using TurnoCajaEntity = Clinica.Api.Modules.Cajas.TurnoCaja.Entity.TurnoCaja;

namespace Clinica.Api.Modules.Cajas.DevolucionCobro.Services;

/// <summary>
/// Devoluciones de dinero de cobros confirmados. El dinero sale del turno abierto del usuario que devuelve
/// (un turno cerrado no se toca), no se supera lo pagado por método y moneda, y el cobro, el pagador y la
/// venta se recalculan. Una devolución no se edita ni se borra: se anula mientras su turno siga abierto.
/// </summary>
public sealed class DevolucionCobroService(
    AppDbContext dbContext,
    ICorrelativoService correlativoService,
    CobroEfectos efectos,
    MovimientoCajaConsulta movimientoConsulta,
    ArqueoCajaResumen arqueoResumen
) : IDevolucionCobroService
{
    private AppDbContext DbContext { get; } = dbContext;

    private DbSet<DevolucionCobroEntity> Entities =>
        DbContext.Set<DevolucionCobroEntity>();

    public async Task<PagedResult<DevolucionCobroResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        int? cobroId = null,
        CancellationToken cancellationToken = default)
    {
        var query = BuildQuery().AsNoTracking();

        if (cobroId.HasValue)
            query = query.Where(x => x.CobroId == cobroId.Value);

        var normalizedSearch = string.IsNullOrWhiteSpace(search)
            ? null
            : search.Trim();

        query = ApplySearch(query, normalizedSearch);

        var totalItems = await query.CountAsync(cancellationToken);

        var offset = (pagination.ValidPage - 1)
                     * pagination.ValidPageSize;

        var entities = await ApplyOrder(query)
            .Skip(offset)
            .Take(pagination.ValidPageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<DevolucionCobroResponse>(
            MapToResponseList(entities),
            pagination.ValidPage,
            pagination.ValidPageSize,
            totalItems);
    }

    public async Task<DevolucionCobroResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await BuildQuery()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        if (entity is null)
            throw CreateNotFoundException(id);

        return MapToResponse(entity);
    }

    public async Task<DevolucionCobroResponse> CrearAsync(
        CreateDevolucionCobroRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var tx = await IniciarTransaccionAsync(cancellationToken);

        var cobro = await DbContext.Set<CobroEntity>()
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(
                x => x.Id == request.CobroId && x.Activo,
                cancellationToken)
            ?? throw new NotFoundException("Cobro", request.CobroId);

        if (cobro.Estado is not (EstadoCobro.Confirmado or EstadoCobro.DevueltoParcial))
        {
            throw new ConflictException(
                $"Solo se puede devolver un cobro confirmado; el cobro está {cobro.Estado}.");
        }

        var turno = await ObtenerTurnoAbiertoDelUsuarioAsync(cancellationToken);

        var metodoPago = await DbContext
            .Set<Clinica.Api.Modules.Parametros.MetodoPago.Entity.MetodoPago>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.MetodoPagoId && x.Activo, cancellationToken)
            ?? throw new NotFoundException("MetodoPago", request.MetodoPagoId);

        var existeMoneda = await DbContext
            .Set<Clinica.Api.Modules.Parametros.Moneda.Entity.Moneda>()
            .AnyAsync(x => x.Id == request.MonedaId && x.Activo, cancellationToken);
        if (!existeMoneda)
            throw new NotFoundException("Moneda", request.MonedaId);

        var pagos = cobro.Detalles
            .Where(d => d.Activo &&
                        d.MetodoPagoId == request.MetodoPagoId &&
                        d.MonedaId == request.MonedaId)
            .ToList();

        if (pagos.Count == 0)
        {
            throw new ConflictException(
                "El cobro no se pagó con ese método de pago y moneda: solo se devuelve por la forma en que se cobró.");
        }

        var pagadoMonto = pagos.Sum(x => x.Monto);
        var pagadoBase = pagos.Sum(x => x.MontoMonedaBase);

        var previas = await Entities
            .Where(x =>
                x.Activo &&
                x.CobroId == cobro.Id &&
                x.MetodoPagoId == request.MetodoPagoId &&
                x.MonedaId == request.MonedaId)
            .Select(x => new { x.Monto, x.MontoMonedaBase })
            .ToListAsync(cancellationToken);

        var restanteMonto = pagadoMonto - previas.Sum(x => x.Monto);
        var restanteBase = pagadoBase - previas.Sum(x => x.MontoMonedaBase);
        var monto = Redondear(request.Monto);

        if (monto > restanteMonto)
        {
            throw new ConflictException(
                $"La devolución ({monto:N2}) supera lo que queda por devolver de este cobro con ese método de pago ({restanteMonto:N2}).");
        }

        // El efectivo que se entrega sale de la caja de este turno: si no lo hay, la caja quedaría en
        // negativo y el arqueo no cuadraría. Las demás formas de pago no pasan por el cajón.
        if (metodoPago.Codigo == "EFECTIVO")
        {
            var resumen = await arqueoResumen.ObtenerResumenAsync(turno.Id, cancellationToken);
            var disponible = resumen.Detalles
                .Where(d => d.MetodoPagoId == metodoPago.Id && d.MonedaId == request.MonedaId)
                .Sum(d => d.MontoEsperado);

            if (monto > disponible)
            {
                throw new ConflictException(
                    $"La devolución en efectivo ({monto:N2}) supera el efectivo disponible en su caja ({disponible:N2}).");
            }
        }

        // Se devuelve al tipo de cambio del pago original; devolver todo lo restante cierra sin residuo.
        var tipoCambio = pagadoMonto > 0
            ? decimal.Round(pagadoBase / pagadoMonto, 6)
            : 1m;
        var montoBase = monto == restanteMonto
            ? restanteBase
            : Math.Min(Redondear(monto * pagadoBase / pagadoMonto), restanteBase);

        var fechaHora = DateTime.UtcNow;

        var correlativo = await correlativoService.GenerarAsync(
            new GenerarCorrelativoRequest
            {
                Codigo = "DEV",
                Gestion = fechaHora.Year,
                Prefijo = "DEV",
                Longitud = 6
            },
            cancellationToken);

        var entity = new DevolucionCobroEntity
        {
            Numero = correlativo.NumeroFormateado,
            CobroId = cobro.Id,
            TurnoCajaId = turno.Id,
            MetodoPagoId = request.MetodoPagoId,
            MonedaId = request.MonedaId,
            FechaHora = fechaHora,
            Monto = monto,
            TipoCambio = tipoCambio,
            MontoMonedaBase = montoBase,
            Motivo = request.Motivo.Trim(),
            Activo = true
        };

        await Entities.AddAsync(entity, cancellationToken);
        await efectos.RegistrarMovimientoCajaPorDevolucionAsync(entity, cobro.Numero, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);

        await RecalcularCobroYVentaAsync(cobro, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);

        if (tx is not null) await tx.CommitAsync(cancellationToken);

        return await ObtenerAsync(entity.Id, cancellationToken);
    }

    public async Task<DevolucionCobroResponse> AnularAsync(
        int id,
        AnularDevolucionCobroRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var tx = await IniciarTransaccionAsync(cancellationToken);

        var entity = await Entities
            .Include(x => x.Cobro)
            .Include(x => x.TurnoCaja)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw CreateNotFoundException(id);

        if (!entity.Activo)
            throw new ConflictException("La devolución ya se encuentra anulada.");

        if (entity.TurnoCaja.Estado != EstadoTurnoCaja.Abierto)
        {
            throw new ConflictException(
                "No se puede anular una devolución de un turno cerrado: el dinero ya salió de esa caja.");
        }

        if (!movimientoConsulta.EsAdministrador())
        {
            var empleadoId = await movimientoConsulta.ObtenerEmpleadoActualIdAsync(cancellationToken);
            if (empleadoId is null || entity.TurnoCaja.EmpleadoId != empleadoId.Value)
            {
                throw new ConflictException(
                    "Solo puede anular devoluciones de su propio turno de caja.");
            }
        }

        entity.Activo = false;
        entity.MotivoAnulacion = request.Motivo.Trim();
        entity.FechaHoraAnulacion = DateTime.UtcNow;

        await efectos.AnularMovimientoCajaPorDevolucionAsync(entity, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);

        await RecalcularCobroYVentaAsync(entity.Cobro, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);

        if (tx is not null) await tx.CommitAsync(cancellationToken);

        return await ObtenerAsync(entity.Id, cancellationToken);
    }

    /// <summary>Cobro Confirmado / DevueltoParcial / Devuelto según lo devuelto, y estado de pagador y venta.</summary>
    private async Task RecalcularCobroYVentaAsync(
        CobroEntity cobro,
        CancellationToken cancellationToken)
    {
        var devuelto = await Entities
            .Where(x => x.Activo && x.CobroId == cobro.Id)
            .SumAsync(x => x.MontoMonedaBase, cancellationToken);

        cobro.Estado = devuelto <= 0
            ? EstadoCobro.Confirmado
            : devuelto >= cobro.Total
                ? EstadoCobro.Devuelto
                : EstadoCobro.DevueltoParcial;

        await efectos.SincronizarEstadoVentaYPagadorAsync(
            cobro.VentaPagadorId,
            cancellationToken);
    }

    private async Task<TurnoCajaEntity> ObtenerTurnoAbiertoDelUsuarioAsync(
        CancellationToken cancellationToken)
    {
        var empleadoId = await movimientoConsulta.ObtenerEmpleadoActualIdAsync(cancellationToken);

        var turno = empleadoId is null
            ? null
            : await DbContext.Set<TurnoCajaEntity>()
                .FirstOrDefaultAsync(
                    x => x.EmpleadoId == empleadoId.Value &&
                         x.Estado == EstadoTurnoCaja.Abierto &&
                         x.Activo,
                    cancellationToken);

        return turno ?? throw new ConflictException(
            "Debe tener un turno de caja abierto para registrar una devolución: el dinero sale de su caja.");
    }

    private async Task<IDbContextTransaction?> IniciarTransaccionAsync(
        CancellationToken cancellationToken)
    {
        return DbContext.Database.CurrentTransaction is null
            ? await DbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken)
            : null;
    }

    private static decimal Redondear(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private IQueryable<DevolucionCobroEntity> BuildQuery()
    {
        return Entities
            .Include(x => x.Cobro)
            .Include(x => x.TurnoCaja).ThenInclude(t => t.Caja)
            .Include(x => x.TurnoCaja).ThenInclude(t => t.Empleado).ThenInclude(e => e.Persona)
            .Include(x => x.MetodoPago)
            .Include(x => x.Moneda);
    }

    private static IQueryable<DevolucionCobroEntity> ApplyOrder(
        IQueryable<DevolucionCobroEntity> query)
    {
        return query
            .OrderByDescending(x => x.FechaHora)
            .ThenByDescending(x => x.Id);
    }

    private static IQueryable<DevolucionCobroEntity> ApplySearch(
        IQueryable<DevolucionCobroEntity> query,
        string? search)
    {
        if (search is null)
            return query;

        return query.Where(x =>
            x.Numero.Contains(search) ||
            x.Motivo.Contains(search));
    }

    private static DevolucionCobroResponse MapToResponse(
        DevolucionCobroEntity entity)
    {
        return new DevolucionCobroResponse
        {
            Id = entity.Id,
            Numero = entity.Numero,
            Cobro = MapCobroInfo(entity.Cobro),
            TurnoCaja = MapTurnoCajaInfo(entity.TurnoCaja),
            MetodoPago = MapMetodoPagoInfo(entity.MetodoPago),
            Moneda = MapMonedaInfo(entity.Moneda),
            FechaHora = entity.FechaHora,
            Monto = entity.Monto,
            TipoCambio = entity.TipoCambio,
            MontoMonedaBase = entity.MontoMonedaBase,
            Motivo = entity.Motivo,
            MotivoAnulacion = entity.MotivoAnulacion,
            FechaHoraAnulacion = entity.FechaHoraAnulacion,
            Activo = entity.Activo,
            FechaCreacion = entity.FechaCreacion,
            FechaModificacion = entity.FechaModificacion,
            CreadoPor = entity.CreadoPor,
            ModificadoPor = entity.ModificadoPor
        };
    }

    private static IReadOnlyCollection<DevolucionCobroResponse>
        MapToResponseList(IEnumerable<DevolucionCobroEntity> entities)
    {
        return entities.Select(MapToResponse).ToList();
    }

    private static CobroInfo? MapCobroInfo(CobroEntity? cobro)
    {
        if (cobro is null)
            return null;

        return new CobroInfo
        {
            Id = cobro.Id,
            Numero = cobro.Numero,
            FechaHora = cobro.FechaHora,
            Total = cobro.Total,
            Estado = cobro.Estado
        };
    }

    private static TurnoCajaInfo? MapTurnoCajaInfo(TurnoCajaEntity? turno)
    {
        if (turno is null)
            return null;

        return new TurnoCajaInfo
        {
            Id = turno.Id,
            Caja = MapCajaInfo(turno.Caja),
            Empleado = MapEmpleadoInfo(turno.Empleado),
            FechaHoraApertura = turno.FechaHoraApertura,
            MontoInicial = turno.MontoInicial,
            ObservacionApertura = turno.ObservacionApertura,
            FechaHoraCierre = turno.FechaHoraCierre,
            ObservacionCierre = turno.ObservacionCierre,
            Estado = turno.Estado
        };
    }

    private static CajaInfo? MapCajaInfo(
        Clinica.Api.Modules.Cajas.Caja.Entity.Caja? caja)
    {
        if (caja is null)
            return null;

        return new CajaInfo
        {
            Id = caja.Id,
            Codigo = caja.Codigo,
            Nombre = caja.Nombre
        };
    }

    private static EmpleadoInfo? MapEmpleadoInfo(
        Clinica.Api.Modules.RecursosHumanos.Empleado.Entity.Empleado? empleado)
    {
        if (empleado is null)
            return null;

        var nombreCompleto = string.Join(" ",
            new[]
            {
                empleado.Persona?.Nombres,
                empleado.Persona?.ApellidoPaterno,
                empleado.Persona?.ApellidoMaterno
            }.Where(x => !string.IsNullOrWhiteSpace(x)));

        return new EmpleadoInfo
        {
            Id = empleado.Id,
            CodigoEmpleado = empleado.CodigoEmpleado,
            NombreCompleto = nombreCompleto
        };
    }

    private static MetodoPagoInfo? MapMetodoPagoInfo(
        Clinica.Api.Modules.Parametros.MetodoPago.Entity.MetodoPago? metodoPago)
    {
        if (metodoPago is null)
            return null;

        return new MetodoPagoInfo
        {
            Id = metodoPago.Id,
            Codigo = metodoPago.Codigo,
            Nombre = metodoPago.Nombre
        };
    }

    private static MonedaInfo? MapMonedaInfo(
        Clinica.Api.Modules.Parametros.Moneda.Entity.Moneda? moneda)
    {
        if (moneda is null)
            return null;

        return new MonedaInfo
        {
            Id = moneda.Id,
            Codigo = moneda.Codigo,
            Nombre = moneda.Nombre,
            Simbolo = moneda.Simbolo
        };
    }

    private static NotFoundException CreateNotFoundException(int id)
    {
        return new NotFoundException(typeof(DevolucionCobroEntity).Name, id);
    }
}
