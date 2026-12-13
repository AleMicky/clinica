using Clinica.Api.Modules.Almacenes.BajaInventario.Dtos;
using Clinica.Api.Modules.Almacenes.BajaInventario.Enums;
using Clinica.Api.Modules.Almacenes.BajaInventario.Services;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Enums;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Entity;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Enums;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Almacenes;

public sealed class BajaInventarioTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private async Task<InventarioData> EscenarioAsync()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        _app.Db.Add(new TipoMovimientoInventario
        {
            Codigo = "VENCIMIENTO", Nombre = "Baja por vencimiento", Naturaleza = NaturalezaMovimiento.Salida
        });
        await _app.Db.SaveChangesAsync();

        var movimientos = _app.Get<IMovimientoInventarioService>();
        var entrada = await movimientos.CrearAsync(new CreateMovimientoInventarioRequest
        {
            TipoMovimientoInventarioId = data.TipoEntradaId,
            AlmacenId = data.AlmacenId,
            FechaMovimiento = DateTime.UtcNow,
            Detalles =
            [
                new MovimientoInventarioDetalleRequest
                    { ProductoId = data.ProductoId, Cantidad = 10, CostoUnitario = 5m }
            ]
        });
        await movimientos.ConfirmarAsync(entrada.Id);
        return data;
    }

    private async Task<int> CrearBajaAsync(InventarioData data, decimal cantidad)
    {
        var baja = await _app.Get<IBajaInventarioService>().CrearAsync(new CreateBajaInventarioRequest
        {
            AlmacenId = data.AlmacenId,
            Tipo = TipoBajaInventario.Vencimiento,
            Fecha = DateTime.UtcNow,
            Motivo = "Lote vencido",
            Detalles = [new BajaInventarioDetalleRequest { ProductoId = data.ProductoId, Cantidad = cantidad }]
        });
        return baja.Id;
    }

    private async Task<decimal> StockAsync() =>
        await _app.Db.Existencias.Select(x => x.Cantidad).SingleAsync();

    [Fact]
    public async Task Confirmar_descuenta_el_stock_y_guarda_el_vinculo_con_el_movimiento()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IBajaInventarioService>();
        var id = await CrearBajaAsync(data, 4);

        var confirmada = await service.ConfirmarAsync(id);

        Assert.Equal(EstadoBajaInventario.Confirmado, confirmada.Estado);
        Assert.Equal(6m, await StockAsync());
        Assert.NotNull(confirmada.MovimientoInventarioId);
    }

    [Fact]
    public async Task Confirmar_dos_veces_no_descuenta_dos_veces()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IBajaInventarioService>();
        var id = await CrearBajaAsync(data, 4);
        await service.ConfirmarAsync(id);

        await Assert.ThrowsAsync<ConflictException>(() => service.ConfirmarAsync(id));
        Assert.Equal(6m, await StockAsync());
    }

    [Fact]
    public async Task Confirmar_sin_stock_suficiente_es_rechazado_y_la_baja_sigue_en_borrador()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IBajaInventarioService>();
        var id = await CrearBajaAsync(data, 11);

        await Assert.ThrowsAsync<BusinessException>(() => service.ConfirmarAsync(id));

        Assert.Equal(10m, await StockAsync());
        Assert.Equal(EstadoBajaInventario.Borrador,
            (await _app.Db.BajasInventario.SingleAsync(x => x.Id == id)).Estado);
    }

    [Fact]
    public async Task Anular_una_baja_confirmada_devuelve_el_stock_y_anula_el_movimiento()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IBajaInventarioService>();
        var id = await CrearBajaAsync(data, 4);
        var confirmada = await service.ConfirmarAsync(id);

        var anulada = await service.AnularAsync(id, new AnularBajaInventarioRequest { MotivoAnulacion = "Error de carga" });

        Assert.Equal(EstadoBajaInventario.Anulado, anulada.Estado);
        Assert.Equal("Error de carga", anulada.MotivoAnulacion);
        Assert.Equal(10m, await StockAsync());
        Assert.Equal(EstadoMovimientoInventario.Anulado,
            (await _app.Db.MovimientosInventario.SingleAsync(x => x.Id == confirmada.MovimientoInventarioId)).Estado);
    }

    [Fact]
    public async Task Anular_dos_veces_no_devuelve_el_stock_dos_veces()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IBajaInventarioService>();
        var id = await CrearBajaAsync(data, 4);
        await service.ConfirmarAsync(id);
        await service.AnularAsync(id, new AnularBajaInventarioRequest { MotivoAnulacion = "Error de carga" });

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.AnularAsync(id, new AnularBajaInventarioRequest { MotivoAnulacion = "Otra vez" }));
        Assert.Equal(10m, await StockAsync());
    }

    [Fact]
    public async Task Una_baja_confirmada_sin_vinculo_guardado_se_anula_por_su_referencia()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IBajaInventarioService>();
        var id = await CrearBajaAsync(data, 4);
        await service.ConfirmarAsync(id);

        var baja = await _app.Db.BajasInventario.SingleAsync(x => x.Id == id);
        baja.MovimientoInventarioId = null;
        await _app.Db.SaveChangesAsync();

        await service.AnularAsync(id, new AnularBajaInventarioRequest { MotivoAnulacion = "Error de carga" });

        Assert.Equal(10m, await StockAsync());
    }

    [Fact]
    public async Task Una_baja_en_borrador_no_se_anula()
    {
        var data = await EscenarioAsync();
        var id = await CrearBajaAsync(data, 4);

        await Assert.ThrowsAsync<ConflictException>(() =>
            _app.Get<IBajaInventarioService>().AnularAsync(
                id, new AnularBajaInventarioRequest { MotivoAnulacion = "Prueba" }));
    }
}
