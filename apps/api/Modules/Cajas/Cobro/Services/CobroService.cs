using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.Shared;
using Clinica.Api.Modules.Cajas.Cobro.Dtos;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.Cobro.Mappers;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using System.Data;
using Clinica.Api.Modules.Notificaciones.Dtos;
using Clinica.Api.Modules.Notificaciones.Enums;
using Clinica.Api.Modules.Notificaciones.Services;
using Clinica.Api.Modules.Seguridad.Usuarios.Entity;
using CobroEntity = Clinica.Api.Modules.Cajas.Cobro.Entity.Cobro;
using MovimientoCajaEntity = Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.MovimientoCaja;
using TipoMovimientoCajaEntity = Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.TipoMovimientoCaja;
using ConceptoMovimientoCajaEntity = Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.ConceptoMovimientoCaja;
using Clinica.Api.Modules.Parametros.Moneda.Entity;
using Clinica.Api.Shared.Excel;
using TurnoCajaEntity = Clinica.Api.Modules.Cajas.TurnoCaja.Entity.TurnoCaja;
using VentaPagadorEntity = Clinica.Api.Modules.Ventas.Venta.Entity.VentaPagador;

namespace Clinica.Api.Modules.Cajas.Cobro.Services;

public sealed class CobroService(
    AppDbContext dbContext,
    ICorrelativoService correlativoService,
    ICobroDetalleService cobroDetalleService,
    ICurrentUserService currentUserService,
    INotificacionService notificacionService,
    CobroConsulta consulta
) : ICobroService
{
    private AppDbContext DbContext { get; } = dbContext;
    private DbSet<CobroEntity> Entities => DbContext.Set<CobroEntity>();
    private CobroConsulta Consulta { get; } = consulta;


    public async Task<PagedResult<CobroResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        EstadoCobro? estado = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        CancellationToken cancellationToken = default)
    {
        var query = Consulta.ConRelaciones().AsNoTracking();

        var filtrada = await Consulta.FiltrarAsync(
            query, estado, fechaDesde, fechaHasta, search, cancellationToken);

        if (filtrada is null)
        {
            return new PagedResult<CobroResponse>([], pagination.ValidPage, pagination.ValidPageSize, 0);
        }

        query = filtrada;
        var totalItems = await query.CountAsync(cancellationToken);

        var offset = (pagination.ValidPage - 1) * pagination.ValidPageSize;

        var entities = await CobroConsulta.Ordenar(query)
            .Skip(offset)
            .Take(pagination.ValidPageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<CobroResponse>(
            CobroResponseMapper.ToResponseList(entities),
            pagination.ValidPage,
            pagination.ValidPageSize,
            totalItems);
    }

    public async Task<CobroResponse> ObtenerAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await Consulta.ConRelaciones()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        if (entity is null)
            throw CreateNotFoundException(id);

        return CobroResponseMapper.ToResponse(entity);
    }

    public async Task<CobroResponse> GenerarDesdeVentaAsync(GenerarCobroDesdeVentaRequest request,
        CancellationToken cancellationToken = default)
    {
        var ventaPagador = await DbContext
            .Set<VentaPagadorEntity>()
            .Include(x => x.Venta)
            .FirstOrDefaultAsync(
                x =>
                    x.Id == request.VentaPagadorId &&
                    x.Activo,
                cancellationToken);

        if (ventaPagador is null)
        {
            throw new NotFoundException("VentaPagador", request.VentaPagadorId);
        }

        if (ventaPagador.Estado == EstadoVentaPagador.Pagado)
        {
            throw new ConflictException("El pagador ya se encuentra pagado.");
        }

        if (ventaPagador.Estado == EstadoVentaPagador.Anulado)
        {
            throw new ConflictException("El pagador se encuentra anulado.");
        }

        var caja = await DbContext
            .Set<Clinica.Api.Modules.Cajas.Caja.Entity.Caja>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x =>
                    x.Id == request.CajaId &&
                    x.Activo,
                cancellationToken);

        if (caja is null)
        {
            throw new NotFoundException("Caja", request.CajaId);
        }

        var turnoCaja = await DbContext
            .Set<TurnoCajaEntity>()
            .Include(x => x.Empleado)
            .FirstOrDefaultAsync(
                x =>
                    x.CajaId == request.CajaId &&
                    x.Estado == EstadoTurnoCaja.Abierto &&
                    x.Activo,
                cancellationToken);

        if (turnoCaja is null)
        {
            throw new ConflictException(
                $"La caja '{caja.Nombre}' no tiene un turno abierto.");
        }

        var usuarioId = await DbContext
            .Set<Usuario>()
            .Where(x =>
                x.PersonaId == turnoCaja.Empleado.PersonaId &&
                x.Activo)
            .Select(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (usuarioId == 0)
        {
            throw new ConflictException(
                "El empleado asignado al turno de caja no tiene un usuario activo.");
        }

        var cobroPendiente = await Entities
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x =>
                    x.VentaPagadorId == ventaPagador.Id &&
                    x.Estado == EstadoCobro.Registrado &&
                    x.Activo,
                cancellationToken);

        if (cobroPendiente is not null)
        {
            return await ObtenerAsync(cobroPendiente.Id, cancellationToken);
        }

        var totalCobrado = await Entities
            .Where(x =>
                x.VentaPagadorId == ventaPagador.Id &&
                x.Activo &&
                x.Estado == EstadoCobro.Confirmado)
            .SumAsync(x => x.Total, cancellationToken);

        var saldoPendiente =
            ventaPagador.Monto - totalCobrado;

        if (saldoPendiente <= 0)
        {
            throw new ConflictException("El pagador no tiene saldo pendiente.");
        }

        var fechaHora = DateTime.UtcNow;

        var correlativo = await correlativoService.GenerarAsync(new GenerarCorrelativoRequest
            {
                Codigo = "COB",
                Gestion = fechaHora.Year,
                Prefijo = "COB",
                Longitud = 6
            },
            cancellationToken);

        var cobro = new CobroEntity
        {
            Numero = correlativo.NumeroFormateado,
            TurnoCajaId = turnoCaja.Id,
            VentaPagadorId = ventaPagador.Id,
            FechaHora = fechaHora,
            Total = 0m,
            Estado = EstadoCobro.Registrado,
            Observacion = null,
            MotivoAnulacion = null,
            FechaHoraAnulacion = null,
            Activo = true,
            Detalles = []
        };

        await Entities.AddAsync(cobro, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);

        await notificacionService.CrearAsync(new CrearNotificacionRequest
        {
            UsuarioId = usuarioId,
            Titulo = "Nuevo cobro pendiente",
            Mensaje = $"La venta {ventaPagador.Venta.Numero} tiene un cobro pendiente por Bs {saldoPendiente:N2}.",
            Tipo = TipoNotificacion.Informacion,
            Modulo = "CAJA",
            EntidadTipo = "COBRO",
            EntidadId = cobro.Id.ToString(),
            Url = $"/caja/cobros/{cobro.Id}"
        }, cancellationToken);

        return await ObtenerAsync(cobro.Id, cancellationToken);
    }

    public async Task<CobroResponse> ConfirmarAsync(
        int id,
        ConfirmarCobroRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var tx =
            await DbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var entity = await Consulta.ConRelaciones()
                .FirstOrDefaultAsync(
                    x => x.Id == id && x.Activo,
                    cancellationToken);

            if (entity is null)
                throw CreateNotFoundException(id);

            if (entity.Estado != EstadoCobro.Registrado)
            {
                throw new ConflictException(
                    $"No se puede confirmar un cobro en estado {entity.Estado}.");
            }

            if (entity.TurnoCaja is null)
            {
                throw new ConflictException(
                    "El cobro no tiene un turno de caja asociado.");
            }

            if (!entity.TurnoCaja.Activo ||
                entity.TurnoCaja.Estado != EstadoTurnoCaja.Abierto)
            {
                throw new ConflictException(
                    "El turno de caja se encuentra cerrado.");
            }

            if (entity.VentaPagador is null ||
                !entity.VentaPagador.Activo)
            {
                throw new ConflictException(
                    "El pagador de la venta no se encuentra activo.");
            }

            if (entity.VentaPagador.Estado ==
                EstadoVentaPagador.Anulado)
            {
                throw new ConflictException(
                    "El pagador de la venta se encuentra anulado.");
            }

            if (entity.VentaPagador.Estado ==
                EstadoVentaPagador.Pagado)
            {
                throw new ConflictException(
                    "El pagador ya se encuentra pagado.");
            }

            if (request.Detalles.Count == 0)
            {
                throw new ConflictException(
                    "Debe registrar al menos una forma de pago.");
            }

            await cobroDetalleService.ValidarAsync(
                request.Detalles,
                cancellationToken);

            var totalCobradoAnterior = await Entities
                .Where(x =>
                    x.VentaPagadorId == entity.VentaPagadorId &&
                    x.Id != entity.Id &&
                    x.Activo &&
                    x.Estado == EstadoCobro.Confirmado)
                .SumAsync(
                    x => x.Total,
                    cancellationToken);

            var saldoPendiente =
                entity.VentaPagador.Monto -
                totalCobradoAnterior;

            if (saldoPendiente <= 0)
            {
                throw new ConflictException(
                    "El pagador no tiene saldo pendiente.");
            }

            CobroMapper.UpdateEntity(
                request,
                entity);

            CobroDetalleMapper.ReemplazarDetalles(
                entity,
                request.Detalles);

            CobroDetalleMapper.CalcularTotal(
                entity);

            entity.Observacion =
                CobroDetalleMapper.NormalizarOpcional(
                    entity.Observacion);

            if (entity.Total <= 0)
            {
                throw new ConflictException(
                    "El total del cobro debe ser mayor a cero.");
            }

            if (entity.Total > saldoPendiente)
            {
                throw new ConflictException(
                    $"El monto del cobro ({entity.Total:N2}) " +
                    $"no puede superar el saldo pendiente ({saldoPendiente:N2}).");
            }

            entity.Estado =
                EstadoCobro.Confirmado;

            await DbContext.SaveChangesAsync(
                cancellationToken);

            await SincronizarEstadoVentaYPagadorAsync(
                entity.VentaPagadorId,
                cancellationToken);

            await RegistrarMovimientoCajaPorCobroAsync(
                entity,
                cancellationToken);

            await DbContext.SaveChangesAsync(
                cancellationToken);

            await tx.CommitAsync(
                cancellationToken);

            return await ObtenerAsync(
                entity.Id,
                cancellationToken);
        }
        catch
        {
            await tx.RollbackAsync(
                cancellationToken);

            throw;
        }
    }

    // ============================================================
    // ANULAR
    // ============================================================

    public async Task<CobroResponse> AnularAsync(
        int id,
        AnularCobroRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var tx =
            await DbContext.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            var entity = await Consulta.ConRelaciones()
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (entity is null)
                throw CreateNotFoundException(id);

            if (entity.Estado == EstadoCobro.Anulado)
            {
                throw new ConflictException(
                    "El cobro ya se encuentra anulado.");
            }

            if (entity.Estado == EstadoCobro.Devuelto)
            {
                throw new ConflictException(
                    "No se puede anular un cobro que ya fue devuelto.");
            }

            if (entity.Estado == EstadoCobro.DevueltoParcial)
            {
                throw new ConflictException(
                    "No se puede anular un cobro con devolución parcial.");
            }

            if (string.IsNullOrWhiteSpace(
                    request.MotivoAnulacion))
            {
                throw new ConflictException(
                    "El motivo de anulación es obligatorio.");
            }

            if (entity.Estado == EstadoCobro.Confirmado &&
                entity.TurnoCaja.Estado == EstadoTurnoCaja.Cerrado)
            {
                throw new ConflictException(
                    "No se puede anular un cobro de un turno cerrado. " +
                    "Debe registrar una devolución.");
            }

            var estabaConfirmado =
                entity.Estado == EstadoCobro.Confirmado;

            entity.Estado =
                EstadoCobro.Anulado;

            entity.MotivoAnulacion =
                request.MotivoAnulacion.Trim();

            entity.FechaHoraAnulacion =
                DateTime.UtcNow;

            entity.Activo =
                true;

            await DbContext.SaveChangesAsync(
                cancellationToken);

            await SincronizarEstadoVentaYPagadorAsync(
                entity.VentaPagadorId,
                cancellationToken);

            if (estabaConfirmado)
            {
                await RegistrarReversionMovimientoCajaPorCobroAsync(
                    entity,
                    entity.MotivoAnulacion,
                    cancellationToken);
            }

            await DbContext.SaveChangesAsync(
                cancellationToken);

            await tx.CommitAsync(
                cancellationToken);

            return await ObtenerAsync(
                entity.Id,
                cancellationToken);
        }
        catch
        {
            await tx.RollbackAsync(
                cancellationToken);

            throw;
        }
    }

    // ============================================================
    // SINCRONIZAR VENTA / PAGADOR
    // ============================================================

    private async Task SincronizarEstadoVentaYPagadorAsync(
        int ventaPagadorId,
        CancellationToken cancellationToken)
    {
        var ventaPagador = await DbContext
            .Set<VentaPagadorEntity>()
            .Include(x => x.Venta)
            .ThenInclude(x => x.Pagadores)
            .FirstOrDefaultAsync(
                x => x.Id == ventaPagadorId,
                cancellationToken);

        if (ventaPagador is null)
            return;

        var totalCobrado = await Entities
            .Where(x =>
                x.VentaPagadorId == ventaPagador.Id &&
                x.Activo &&
                x.Estado == EstadoCobro.Confirmado)
            .SumAsync(
                x => x.Total,
                cancellationToken);

        if (ventaPagador.Monto > 0 &&
            totalCobrado >= ventaPagador.Monto)
        {
            ventaPagador.Estado =
                EstadoVentaPagador.Pagado;
        }
        else if (totalCobrado > 0)
        {
            ventaPagador.Estado =
                EstadoVentaPagador.ParcialmentePagado;
        }
        else
        {
            ventaPagador.Estado =
                EstadoVentaPagador.Pendiente;
        }

        if (ventaPagador.Venta is null)
            return;

        var pagadoresActivos =
            ventaPagador.Venta.Pagadores
                .Where(x =>
                    x.Activo &&
                    x.Estado != EstadoVentaPagador.Anulado)
                .ToList();

        if (pagadoresActivos.Count > 0 &&
            pagadoresActivos.All(x => x.Estado ==
                                      EstadoVentaPagador.Pagado))
        {
            ventaPagador.Venta.Estado =
                EstadoVenta.Pagada;

            await SincronizarDispensacionConCobroAsync(
                ventaPagador.Id,
                pagada: true,
                cancellationToken);

            return;
        }

        if (pagadoresActivos.Any(x => x.Estado is
                EstadoVentaPagador.Pagado or
                EstadoVentaPagador.ParcialmentePagado))
        {
            ventaPagador.Venta.Estado =
                EstadoVenta.ParcialmentePagada;

            return;
        }

        ventaPagador.Venta.Estado =
            EstadoVenta.PendienteCobro;

        await SincronizarDispensacionConCobroAsync(
            ventaPagador.Id,
            pagada: false,
            cancellationToken);
    }

    private async Task SincronizarDispensacionConCobroAsync(
        int ventaPagadorId,
        bool pagada,
        CancellationToken cancellationToken)
    {
        var cobro = await Entities
            .Include(x => x.Detalles)
            .ThenInclude(d => d.MetodoPago)
            .Where(x => x.VentaPagadorId == ventaPagadorId && x.Activo)
            .OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (cobro is null)
            return;

        await SincronizarCargoInsumoConCobroAsync(cobro, pagada, cancellationToken);

        var dispensacion = await DbContext.Dispensaciones
            .FirstOrDefaultAsync(
                x => x.Activo &&
                     (x.ComprobanteCobro == cobro.Numero ||
                      (cobro.Observacion != null && cobro.Observacion.Contains(x.Numero))),
                cancellationToken);

        if (dispensacion is null)
            return;

        if (pagada && dispensacion.Estado == Clinica.Api.Modules.Farmacia.Dispensacion.Enums.EstadoDispensacion.PendientePago)
        {
            var metodoNombre = cobro.Detalles
                .Where(d => d.Activo && d.MetodoPago != null)
                .Select(d => d.MetodoPago.Nombre)
                .FirstOrDefault() ?? "Caja";

            dispensacion.Estado = Clinica.Api.Modules.Farmacia.Dispensacion.Enums.EstadoDispensacion.Pagado;
            dispensacion.FechaCobro = DateTime.UtcNow;
            dispensacion.UsuarioCobro = currentUserService.UserId?.ToString() ?? "Caja";
            dispensacion.MetodoPago = metodoNombre;
            dispensacion.ComprobanteCobro = cobro.Numero;
        }
        else if (!pagada && dispensacion.Estado == Clinica.Api.Modules.Farmacia.Dispensacion.Enums.EstadoDispensacion.Pagado)
        {
            dispensacion.Estado = Clinica.Api.Modules.Farmacia.Dispensacion.Enums.EstadoDispensacion.PendientePago;
            dispensacion.FechaCobro = null;
            dispensacion.UsuarioCobro = null;
            dispensacion.MetodoPago = null;
        }
    }

    /// <summary>Marca como pagado (o vuelve a pendiente) el cargo de insumos de emergencia/internación del cobro.</summary>
    private async Task SincronizarCargoInsumoConCobroAsync(
        CobroEntity cobro,
        bool pagada,
        CancellationToken cancellationToken)
    {
        var cargo = await DbContext.Set<Clinica.Api.Modules.AtencionClinica.CargosInsumo.Entity.CargoInsumo>()
            .FirstOrDefaultAsync(
                x => x.Activo &&
                     x.Estado != Clinica.Api.Modules.AtencionClinica.CargosInsumo.Entity.EstadoCargoInsumo.Anulado &&
                     (x.ComprobanteCobro == cobro.Numero ||
                      (cobro.Observacion != null && cobro.Observacion.Contains(x.Numero))),
                cancellationToken);

        if (cargo is null)
            return;

        if (pagada)
        {
            cargo.Estado = Clinica.Api.Modules.AtencionClinica.CargosInsumo.Entity.EstadoCargoInsumo.Pagado;
            cargo.FechaCobro = DateTime.UtcNow;
            cargo.ComprobanteCobro = cobro.Numero;
        }
        else
        {
            cargo.Estado = Clinica.Api.Modules.AtencionClinica.CargosInsumo.Entity.EstadoCargoInsumo.PendienteCobro;
            cargo.FechaCobro = null;
        }
    }

    private async Task RegistrarMovimientoCajaPorCobroAsync(
        CobroEntity cobro,
        CancellationToken cancellationToken)
    {
        if (cobro.Total <= 0)
            return;

        var yaExiste = await DbContext.MovimientosCaja
            .AnyAsync(
                x => x.Activo &&
                     x.TurnoCajaId == cobro.TurnoCajaId &&
                     x.NaturalezaAplicada == "ENTRADA" &&
                     x.Referencia == cobro.Numero,
                cancellationToken);

        if (yaExiste)
            return;

        var esFarmacia = await DbContext.Dispensaciones
            .AnyAsync(
                x => x.Activo &&
                     (x.ComprobanteCobro == cobro.Numero ||
                      (cobro.Observacion != null && cobro.Observacion.Contains(x.Numero))),
                cancellationToken);

        var (tipoIngreso, conceptoIngreso) = await DbContext.ObtenerConceptoCajaAsync("ING", esFarmacia ? "ING-FAR" : "ING-OTR", cancellationToken);

        var monedaId = cobro.Detalles
            .Where(d => d.Activo)
            .Select(d => d.MonedaId)
            .FirstOrDefault();

        if (monedaId == 0)
        {
            monedaId = await DbContext.Set<Moneda>()
                .Where(m => m.EsBase && m.Activo)
                .Select(m => m.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (monedaId == 0)
            return;

        DbContext.MovimientosCaja.Add(new MovimientoCajaEntity
        {
            TurnoCajaId = cobro.TurnoCajaId,
            TipoMovimientoCajaId = tipoIngreso.Id,
            ConceptoMovimientoCajaId = conceptoIngreso.Id,
            MonedaId = monedaId,
            FechaHora = DateTime.UtcNow,
            Monto = cobro.Total,
            TipoCambio = 1m,
            MontoMonedaBase = cobro.Total,
            NaturalezaAplicada = "ENTRADA",
            Referencia = cobro.Numero,
            Observacion = cobro.Observacion ?? $"Confirmación de cobro {cobro.Numero}",
            Activo = true
        });
    }

    private async Task RegistrarReversionMovimientoCajaPorCobroAsync(
        CobroEntity cobro,
        string motivoAnulacion,
        CancellationToken cancellationToken)
    {
        if (cobro.Total <= 0)
            return;

        var yaExiste = await DbContext.MovimientosCaja
            .AnyAsync(
                x => x.Activo &&
                     x.TurnoCajaId == cobro.TurnoCajaId &&
                     x.NaturalezaAplicada == "SALIDA" &&
                     x.Referencia == cobro.Numero,
                cancellationToken);

        if (yaExiste)
            return;

        var (tipoEgreso, conceptoDevolucion) = await DbContext.ObtenerConceptoCajaAsync("EGR", "EGR-DEV", cancellationToken);

        var monedaId = cobro.Detalles
            .Where(d => d.Activo)
            .Select(d => d.MonedaId)
            .FirstOrDefault();

        if (monedaId == 0)
        {
            monedaId = await DbContext.Set<Moneda>()
                .Where(m => m.EsBase && m.Activo)
                .Select(m => m.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (monedaId == 0)
            return;

        DbContext.MovimientosCaja.Add(new MovimientoCajaEntity
        {
            TurnoCajaId = cobro.TurnoCajaId,
            TipoMovimientoCajaId = tipoEgreso.Id,
            ConceptoMovimientoCajaId = conceptoDevolucion.Id,
            MonedaId = monedaId,
            FechaHora = DateTime.UtcNow,
            Monto = cobro.Total,
            TipoCambio = 1m,
            MontoMonedaBase = cobro.Total,
            NaturalezaAplicada = "SALIDA",
            Referencia = cobro.Numero,
            Observacion = $"Anulación de cobro {cobro.Numero}: {motivoAnulacion}",
            Activo = true
        });
    }

    // ============================================================
    // QUERY
    // ============================================================

    // ============================================================
    // EXCEPTION
    // ============================================================

    private static NotFoundException CreateNotFoundException(int id)
    {
        return new NotFoundException(typeof(CobroEntity).Name, id);
    }
}