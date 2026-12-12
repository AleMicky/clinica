using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Farmacia.Dispensacion.Dtos;
using Clinica.Api.Modules.Farmacia.Dispensacion.Enums;
using Clinica.Api.Modules.Farmacia.Dispensacion.Services;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Farmacia;

/// <summary>
/// Integración Farmacia → Cajas: con un turno abierto, la dispensación genera una venta y un cobro,
/// y al cobrar o anular deja movimientos de caja.
/// </summary>
public sealed class DispensacionCajaTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private sealed record Escenario(InventarioData Inventario, CajaData Caja);

    private async Task<Escenario> CrearEscenarioAsync()
    {
        await MaestrosData.SembrarAsync(_app);
        var inventario = await InventarioData.CrearAsync(_app.Db);
        var caja = await CajaData.CrearTurnoAbiertoAsync(_app.Db);

        var movimientos = _app.Get<IMovimientoInventarioService>();
        var entrada = await movimientos.CrearAsync(new CreateMovimientoInventarioRequest
        {
            TipoMovimientoInventarioId = inventario.TipoEntradaId,
            AlmacenId = inventario.AlmacenId,
            FechaMovimiento = DateTime.UtcNow,
            Detalles =
            [
                new MovimientoInventarioDetalleRequest
                {
                    ProductoId = inventario.ProductoId,
                    Cantidad = 10m,
                    CostoUnitario = 2m
                }
            ]
        });
        await movimientos.ConfirmarAsync(entrada.Id);

        return new Escenario(inventario, caja);
    }

    private Task<DispensacionResponse> CrearAsync(Escenario e, decimal cantidad = 3m) =>
        _app.Get<IDispensacionService>().CrearAsync(new CreateDispensacionRequest
        {
            Tipo = TipoDispensacion.VentaAmbulatoria,
            AlmacenId = e.Inventario.AlmacenId,
            ClienteNombre = "Cliente de mostrador",
            Detalles =
            [
                new DispensacionDetalleRequest
                {
                    ProductoId = e.Inventario.ProductoId,
                    Cantidad = cantidad,
                    PrecioUnitario = 10m
                }
            ]
        });

    private Task<DispensacionResponse> PagarAsync(int id) =>
        _app.Get<IDispensacionService>().RegistrarCobroAsync(
            id,
            new RegistrarCobroDispensacionRequest { MetodoPago = "Efectivo" });

    private Task<DispensacionResponse> AnularAsync(int id) =>
        _app.Get<IDispensacionService>().AnularAsync(
            id,
            new AnularDispensacionRequest { MotivoAnulacion = "Prueba" });

    private async Task<Clinica.Api.Modules.Cajas.Cobro.Entity.Cobro> CobroAsync()
    {
        _app.Db.ChangeTracker.Clear();
        return await _app.Db.Cobros
            .Include(x => x.Detalles)
            .Include(x => x.VentaPagador).ThenInclude(x => x.Venta)
            .SingleAsync();
    }

    private async Task<List<Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.MovimientoCaja>> MovimientosAsync()
    {
        _app.Db.ChangeTracker.Clear();
        return await _app.Db.MovimientosCaja.OrderBy(x => x.Id).ToListAsync();
    }

    [Fact]
    public async Task Crear_con_turno_abierto_genera_una_venta_y_un_cobro_pendiente()
    {
        var e = await CrearEscenarioAsync();

        var dispensacion = await CrearAsync(e, 3m);

        var cobro = await CobroAsync();
        Assert.Equal(EstadoCobro.Registrado, cobro.Estado);
        Assert.Equal(e.Caja.TurnoId, cobro.TurnoCajaId);
        Assert.Equal(dispensacion.ComprobanteCobro, cobro.Numero);
        Assert.Contains(dispensacion.Numero, cobro.Observacion);
        Assert.Equal(30m, cobro.VentaPagador.Monto);
        Assert.Equal(EstadoVentaPagador.Pendiente, cobro.VentaPagador.Estado);
        Assert.Equal(EstadoVenta.PendienteCobro, cobro.VentaPagador.Venta.Estado);
        Assert.Empty(await MovimientosAsync());
    }

    [Fact]
    public async Task Cobrar_confirma_el_cobro_marca_pagada_la_venta_y_registra_el_ingreso()
    {
        var e = await CrearEscenarioAsync();
        var dispensacion = await CrearAsync(e, 3m);

        var pagada = await PagarAsync(dispensacion.Id);

        Assert.Equal(EstadoDispensacion.Pagado, pagada.Estado);

        var cobro = await CobroAsync();
        Assert.Equal(EstadoCobro.Confirmado, cobro.Estado);
        Assert.Equal(30m, cobro.Total);
        var detalle = Assert.Single(cobro.Detalles);
        Assert.Equal(30m, detalle.Monto);
        Assert.Equal(EstadoVentaPagador.Pagado, cobro.VentaPagador.Estado);
        Assert.Equal(EstadoVenta.Pagada, cobro.VentaPagador.Venta.Estado);

        var movimiento = Assert.Single(await MovimientosAsync());
        Assert.Equal("ENTRADA", movimiento.NaturalezaAplicada);
        Assert.Equal(30m, movimiento.Monto);
        Assert.Equal(e.Caja.TurnoId, movimiento.TurnoCajaId);
    }

    [Fact]
    public async Task Anular_una_dispensacion_cobrada_anula_el_cobro_y_registra_el_egreso()
    {
        var e = await CrearEscenarioAsync();
        var dispensacion = await CrearAsync(e, 3m);
        await PagarAsync(dispensacion.Id);

        await AnularAsync(dispensacion.Id);

        var cobro = await CobroAsync();
        Assert.Equal(EstadoCobro.Anulado, cobro.Estado);
        Assert.Equal(EstadoVentaPagador.Anulado, cobro.VentaPagador.Estado);
        Assert.Equal(EstadoVenta.Anulada, cobro.VentaPagador.Venta.Estado);

        var movimientos = await MovimientosAsync();
        Assert.Equal(2, movimientos.Count);
        Assert.Equal("ENTRADA", movimientos[0].NaturalezaAplicada);
        Assert.Equal("SALIDA", movimientos[1].NaturalezaAplicada);
        Assert.Equal(30m, movimientos[1].Monto);
    }

    [Fact]
    public async Task Anular_una_dispensacion_sin_cobrar_anula_el_cobro_pendiente_sin_mover_dinero()
    {
        var e = await CrearEscenarioAsync();
        var dispensacion = await CrearAsync(e, 3m);

        await AnularAsync(dispensacion.Id);

        var cobro = await CobroAsync();
        Assert.Equal(EstadoCobro.Anulado, cobro.Estado);
        Assert.Equal(EstadoVenta.Anulada, cobro.VentaPagador.Venta.Estado);
        Assert.Empty(await MovimientosAsync());
    }

    [Fact]
    public async Task Dos_dispensaciones_generan_cobros_distintos()
    {
        var e = await CrearEscenarioAsync();

        await CrearAsync(e, 1m);
        await CrearAsync(e, 2m);

        _app.Db.ChangeTracker.Clear();
        Assert.Equal(2, await _app.Db.Cobros.CountAsync());
        Assert.Equal(2, await _app.Db.Ventas.CountAsync());
    }
}
