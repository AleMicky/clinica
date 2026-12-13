using Clinica.Api.Modules.Almacenes.AlertasStock.Enums;
using Clinica.Api.Modules.Almacenes.AlertasStock.Services;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Almacenes;

public sealed class AlertasStockTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static DateOnly EnDias(int dias) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(dias);

    private async Task MoverAsync(InventarioData data, int tipoId, decimal cantidad,
        string? lote = null, DateOnly? vencimiento = null)
    {
        var service = _app.Get<IMovimientoInventarioService>();
        var creado = await service.CrearAsync(new CreateMovimientoInventarioRequest
        {
            TipoMovimientoInventarioId = tipoId,
            AlmacenId = data.AlmacenId,
            FechaMovimiento = DateTime.UtcNow,
            Detalles =
            [
                new MovimientoInventarioDetalleRequest
                {
                    ProductoId = data.ProductoId,
                    Cantidad = cantidad,
                    CostoUnitario = tipoId == data.TipoEntradaId ? 5m : null,
                    NumeroLote = lote,
                    FechaVencimiento = vencimiento
                }
            ]
        });
        await service.ConfirmarAsync(creado.Id);
    }

    private async Task FijarStockMinimoAsync(decimal minimo)
    {
        var producto = await _app.Db.Productos.SingleAsync();
        producto.StockMinimo = minimo;
        await _app.Db.SaveChangesAsync();
    }

    [Fact]
    public async Task Un_producto_sin_disponible_genera_alerta_de_sin_stock()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        await MoverAsync(data, data.TipoEntradaId, 10);
        await MoverAsync(data, data.TipoSalidaId, 10);

        var alertas = await _app.Get<IAlertasStockService>().ObtenerAlertasAsync(null, null);

        var alerta = Assert.Single(alertas);
        Assert.Equal(TipoAlertaStock.SinStock, alerta.Tipo);
        Assert.Equal("Almacén central", alerta.AlmacenNombre);
        Assert.Equal("PROD-01", alerta.ProductoCodigo);
    }

    [Fact]
    public async Task El_stock_en_o_bajo_el_minimo_genera_alerta_de_stock_bajo_y_sobre_el_minimo_no()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        await FijarStockMinimoAsync(5m);
        await MoverAsync(data, data.TipoEntradaId, 5);

        var service = _app.Get<IAlertasStockService>();
        var bajo = Assert.Single(await service.ObtenerAlertasAsync(null, null));
        Assert.Equal(TipoAlertaStock.StockBajo, bajo.Tipo);
        Assert.Equal(5m, bajo.StockMinimo);

        await MoverAsync(data, data.TipoEntradaId, 1);
        Assert.Empty(await service.ObtenerAlertasAsync(null, null));
    }

    [Fact]
    public async Task Sin_stock_minimo_configurado_no_hay_alerta_de_stock_bajo()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        await MoverAsync(data, data.TipoEntradaId, 1);

        Assert.Empty(await _app.Get<IAlertasStockService>().ObtenerAlertasAsync(null, null));
    }

    [Fact]
    public async Task Las_partidas_vencidas_y_proximas_a_vencer_se_distinguen_y_calculan_los_dias()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        await MoverAsync(data, data.TipoEntradaId, 4, "PRONTO", EnDias(10));
        await MoverAsync(data, data.TipoEntradaId, 4, "LEJOS", EnDias(200));
        await MoverAsync(data, data.TipoEntradaId, 4, "VIEJO", EnDias(5));
        // Una entrada no admite fechas pasadas: el lote se vence después de recibirlo.
        var viejo = await _app.Db.PartidasInventario.SingleAsync(x => x.NumeroPartida == "VIEJO");
        viejo.FechaVencimiento = EnDias(-3);
        await _app.Db.SaveChangesAsync();

        var alertas = await _app.Get<IAlertasStockService>().ObtenerAlertasAsync(null, null, 30);

        Assert.Equal(2, alertas.Count);
        var proximo = alertas.Single(a => a.Tipo == TipoAlertaStock.ProximoVencer);
        var vencido = alertas.Single(a => a.Tipo == TipoAlertaStock.Vencido);
        Assert.Equal(10, proximo.DiasParaVencer);
        Assert.Equal(-3, vencido.DiasParaVencer);
        Assert.Equal(4m, vencido.CantidadDisponible);
    }

    [Fact]
    public async Task El_filtro_por_tipo_y_por_almacen_se_aplica()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        await MoverAsync(data, data.TipoEntradaId, 4, "PRONTO", EnDias(10));
        var service = _app.Get<IAlertasStockService>();

        Assert.Single(await service.ObtenerAlertasAsync(null, TipoAlertaStock.ProximoVencer, 30));
        Assert.Empty(await service.ObtenerAlertasAsync(null, TipoAlertaStock.Vencido, 30));
        Assert.Empty(await service.ObtenerAlertasAsync(null, TipoAlertaStock.ProximoVencer, 5));
        Assert.Empty(await service.ObtenerAlertasAsync(data.AlmacenId + 99, null, 30));
    }
}
