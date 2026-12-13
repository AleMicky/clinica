using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.Shared;
using Clinica.Api.Modules.Parametros.Moneda.Entity;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Shared.Abstractions;
using Microsoft.EntityFrameworkCore;
using CobroEntity = Clinica.Api.Modules.Cajas.Cobro.Entity.Cobro;
using DevolucionCobroEntity = Clinica.Api.Modules.Cajas.DevolucionCobro.Entity.DevolucionCobro;
using MovimientoCajaEntity = Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.MovimientoCaja;
using VentaPagadorEntity = Clinica.Api.Modules.Ventas.Venta.Entity.VentaPagador;

namespace Clinica.Api.Modules.Cajas.Cobro.Services;

/// <summary>
/// Efectos de confirmar o anular un cobro sobre otros módulos: estado del pagador y de la venta,
/// dispensación de farmacia asociada y movimientos de caja. No abre transacciones ni guarda
/// por su cuenta el cambio final: lo controla el servicio que lo invoca.
/// </summary>
public sealed class CobroEfectos(
    AppDbContext dbContext,
    ICurrentUserService currentUserService)
{
    private AppDbContext DbContext { get; } = dbContext;
    private DbSet<CobroEntity> Entities => DbContext.Set<CobroEntity>();

    /// <summary>Estados de un cobro que retienen dinero recibido (las devoluciones se restan aparte).</summary>
    public static readonly EstadoCobro[] EstadosConDinero =
        [EstadoCobro.Confirmado, EstadoCobro.DevueltoParcial, EstadoCobro.Devuelto];

    /// <summary>Dinero que el pagador tiene efectivamente pagado: cobros recibidos menos devoluciones vigentes.</summary>
    public async Task<decimal> TotalNetoCobradoAsync(
        int ventaPagadorId,
        CancellationToken cancellationToken)
    {
        var cobrado = await Entities
            .Where(x =>
                x.VentaPagadorId == ventaPagadorId &&
                x.Activo &&
                EstadosConDinero.Contains(x.Estado))
            .SumAsync(x => x.Total, cancellationToken);

        var devuelto = await DbContext.Set<DevolucionCobroEntity>()
            .Where(x =>
                x.Activo &&
                x.Cobro.VentaPagadorId == ventaPagadorId)
            .SumAsync(x => x.MontoMonedaBase, cancellationToken);

        return cobrado - devuelto;
    }

    public async Task SincronizarEstadoVentaYPagadorAsync(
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

        var totalCobrado = await TotalNetoCobradoAsync(
            ventaPagador.Id,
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

    public async Task SincronizarDispensacionConCobroAsync(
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

    public async Task RegistrarMovimientoCajaPorCobroAsync(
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
            EsAutomatico = true,
            Referencia = cobro.Numero,
            Observacion = cobro.Observacion ?? $"Confirmación de cobro {cobro.Numero}",
            Activo = true
        });
    }

    public async Task RegistrarReversionMovimientoCajaPorCobroAsync(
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
            EsAutomatico = true,
            Referencia = cobro.Numero,
            Observacion = $"Anulación de cobro {cobro.Numero}: {motivoAnulacion}",
            Activo = true
        });
    }

    /// <summary>Salida de caja por una devolución, en el turno donde se entrega el dinero.</summary>
    public async Task RegistrarMovimientoCajaPorDevolucionAsync(
        DevolucionCobroEntity devolucion,
        string numeroCobro,
        CancellationToken cancellationToken)
    {
        var (tipoEgreso, conceptoDevolucion) = await DbContext.ObtenerConceptoCajaAsync(
            "EGR", "EGR-DEV", cancellationToken);

        DbContext.MovimientosCaja.Add(new MovimientoCajaEntity
        {
            TurnoCajaId = devolucion.TurnoCajaId,
            TipoMovimientoCajaId = tipoEgreso.Id,
            ConceptoMovimientoCajaId = conceptoDevolucion.Id,
            MonedaId = devolucion.MonedaId,
            FechaHora = devolucion.FechaHora,
            Monto = devolucion.Monto,
            TipoCambio = devolucion.TipoCambio,
            MontoMonedaBase = devolucion.MontoMonedaBase,
            NaturalezaAplicada = "SALIDA",
            EsAutomatico = true,
            Referencia = devolucion.Numero,
            Observacion = $"Devolución {devolucion.Numero} del cobro {numeroCobro}: {devolucion.Motivo}",
            Activo = true
        });
    }

    /// <summary>Deja sin efecto el movimiento de una devolución anulada (su turno sigue abierto).</summary>
    public async Task AnularMovimientoCajaPorDevolucionAsync(
        DevolucionCobroEntity devolucion,
        CancellationToken cancellationToken)
    {
        var movimientos = await DbContext.MovimientosCaja
            .Where(x =>
                x.Activo &&
                x.EsAutomatico &&
                x.TurnoCajaId == devolucion.TurnoCajaId &&
                x.NaturalezaAplicada == "SALIDA" &&
                x.Referencia == devolucion.Numero)
            .ToListAsync(cancellationToken);

        foreach (var movimiento in movimientos)
            movimiento.Activo = false;
    }
}
