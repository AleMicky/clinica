using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.Farmacia.Dispensacion.Dtos;
using Clinica.Api.Modules.Farmacia.Dispensacion.Enums;
using Clinica.Api.Modules.Farmacia.Dispensacion.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Farmacia;

/// <summary>
/// Dispensación sin turno de caja abierto: se prueba la reserva, entrega y devolución de stock.
/// (Sin turno, la dispensación no genera cobro en caja.)
/// </summary>
public sealed class DispensacionTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    /// <summary>Deja 10 unidades del producto en el almacén.</summary>
    private async Task<InventarioData> CrearStockAsync(decimal cantidad = 10m)
    {
        await MaestrosData.SembrarAsync(_app);
        var data = await InventarioData.CrearAsync(_app.Db);
        var movimientos = _app.Get<IMovimientoInventarioService>();

        var entrada = await movimientos.CrearAsync(new CreateMovimientoInventarioRequest
        {
            TipoMovimientoInventarioId = data.TipoEntradaId,
            AlmacenId = data.AlmacenId,
            FechaMovimiento = DateTime.UtcNow,
            Detalles =
            [
                new MovimientoInventarioDetalleRequest
                {
                    ProductoId = data.ProductoId,
                    Cantidad = cantidad,
                    CostoUnitario = 2m
                }
            ]
        });
        await movimientos.ConfirmarAsync(entrada.Id);
        return data;
    }

    private static CreateDispensacionRequest Request(InventarioData data, params decimal[] cantidades) => new()
    {
        Tipo = TipoDispensacion.VentaAmbulatoria,
        AlmacenId = data.AlmacenId,
        ClienteNombre = "Cliente de mostrador",
        Detalles = cantidades
            .Select(c => new DispensacionDetalleRequest
            {
                ProductoId = data.ProductoId,
                Cantidad = c,
                PrecioUnitario = 10m
            })
            .ToList()
    };

    private async Task<(decimal Cantidad, decimal Reservada)> StockAsync()
    {
        _app.Db.ChangeTracker.Clear();
        var existencia = await _app.Db.Existencias.SingleAsync();
        return (existencia.Cantidad, existencia.CantidadReservada);
    }

    private Task<DispensacionResponse> PagarAsync(int id) =>
        _app.Get<IDispensacionService>().RegistrarCobroAsync(
            id,
            new RegistrarCobroDispensacionRequest { MetodoPago = "Efectivo" });

    [Fact]
    public async Task Crear_reserva_el_stock_sin_descontarlo_y_queda_pendiente_de_pago()
    {
        var data = await CrearStockAsync(10m);

        var dispensacion = await _app.Get<IDispensacionService>().CrearAsync(Request(data, 3m));

        Assert.Equal(EstadoDispensacion.PendientePago, dispensacion.Estado);
        Assert.Equal(30m, dispensacion.Total);
        Assert.Equal((10m, 3m), await StockAsync());
    }

    [Fact]
    public async Task Crear_con_stock_insuficiente_es_rechazado_y_no_reserva_nada()
    {
        var data = await CrearStockAsync(10m);

        await Assert.ThrowsAsync<BusinessException>(() =>
            _app.Get<IDispensacionService>().CrearAsync(Request(data, 11m)));

        Assert.Equal((10m, 0m), await StockAsync());
    }

    [Fact]
    public async Task El_stock_reservado_por_otra_dispensacion_no_esta_disponible()
    {
        var data = await CrearStockAsync(10m);
        var service = _app.Get<IDispensacionService>();

        await service.CrearAsync(Request(data, 8m));

        await Assert.ThrowsAsync<BusinessException>(() => service.CrearAsync(Request(data, 3m)));
        Assert.Equal((10m, 8m), await StockAsync());
    }

    [Fact]
    public async Task Varias_lineas_del_mismo_producto_se_suman_para_validar_el_stock()
    {
        var data = await CrearStockAsync(10m);

        await Assert.ThrowsAsync<BusinessException>(() =>
            _app.Get<IDispensacionService>().CrearAsync(Request(data, 6m, 6m)));

        Assert.Equal((10m, 0m), await StockAsync());
    }

    [Fact]
    public async Task Crear_sin_detalles_o_con_cantidad_cero_es_rechazado()
    {
        var data = await CrearStockAsync();
        var service = _app.Get<IDispensacionService>();

        await Assert.ThrowsAsync<BusinessException>(() => service.CrearAsync(Request(data)));
        await Assert.ThrowsAsync<BusinessException>(() => service.CrearAsync(Request(data, 0m)));
    }

    [Fact]
    public async Task No_se_puede_entregar_una_dispensacion_sin_pagar()
    {
        var data = await CrearStockAsync();
        var service = _app.Get<IDispensacionService>();
        var dispensacion = await service.CrearAsync(Request(data, 2m));

        await Assert.ThrowsAsync<BusinessException>(() => service.EntregarMedicamentosAsync(dispensacion.Id));

        Assert.Equal((10m, 2m), await StockAsync());
    }

    [Fact]
    public async Task Pagar_y_entregar_descuenta_el_stock_y_libera_la_reserva()
    {
        var data = await CrearStockAsync(10m);
        var service = _app.Get<IDispensacionService>();
        var dispensacion = await service.CrearAsync(Request(data, 4m));

        var pagada = await PagarAsync(dispensacion.Id);
        Assert.Equal(EstadoDispensacion.Pagado, pagada.Estado);

        var entregada = await service.EntregarMedicamentosAsync(dispensacion.Id);

        Assert.Equal(EstadoDispensacion.Entregado, entregada.Estado);
        Assert.Equal((6m, 0m), await StockAsync());
    }

    [Fact]
    public async Task No_se_puede_entregar_dos_veces()
    {
        var data = await CrearStockAsync(10m);
        var service = _app.Get<IDispensacionService>();
        var dispensacion = await service.CrearAsync(Request(data, 4m));
        await PagarAsync(dispensacion.Id);
        await service.EntregarMedicamentosAsync(dispensacion.Id);

        await Assert.ThrowsAsync<BusinessException>(() => service.EntregarMedicamentosAsync(dispensacion.Id));
        Assert.Equal((6m, 0m), await StockAsync());
    }

    [Fact]
    public async Task Anular_una_dispensacion_pendiente_libera_la_reserva()
    {
        var data = await CrearStockAsync(10m);
        var service = _app.Get<IDispensacionService>();
        var dispensacion = await service.CrearAsync(Request(data, 4m));

        var anulada = await service.AnularAsync(
            dispensacion.Id,
            new AnularDispensacionRequest { MotivoAnulacion = "El cliente desistió" });

        Assert.Equal(EstadoDispensacion.Anulado, anulada.Estado);
        Assert.Equal((10m, 0m), await StockAsync());
    }

    [Fact]
    public async Task Anular_una_dispensacion_entregada_devuelve_el_stock()
    {
        var data = await CrearStockAsync(10m);
        var service = _app.Get<IDispensacionService>();
        var dispensacion = await service.CrearAsync(Request(data, 4m));
        await PagarAsync(dispensacion.Id);
        await service.EntregarMedicamentosAsync(dispensacion.Id);

        await service.AnularAsync(
            dispensacion.Id,
            new AnularDispensacionRequest { MotivoAnulacion = "Devolución del cliente" });

        Assert.Equal((10m, 0m), await StockAsync());
    }

    [Fact]
    public async Task No_se_puede_anular_dos_veces()
    {
        var data = await CrearStockAsync();
        var service = _app.Get<IDispensacionService>();
        var dispensacion = await service.CrearAsync(Request(data, 1m));
        await service.AnularAsync(dispensacion.Id, new AnularDispensacionRequest { MotivoAnulacion = "Error" });

        await Assert.ThrowsAsync<BusinessException>(() =>
            service.AnularAsync(dispensacion.Id, new AnularDispensacionRequest { MotivoAnulacion = "Otra vez" }));
        Assert.Equal((10m, 0m), await StockAsync());
    }
}
