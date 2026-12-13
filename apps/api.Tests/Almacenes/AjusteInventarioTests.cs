using Clinica.Api.Modules.Almacenes.AjusteInventario.Dtos;
using Clinica.Api.Modules.Almacenes.AjusteInventario.Enums;
using Clinica.Api.Modules.Almacenes.AjusteInventario.Services;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Enums;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Entity;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Enums;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Almacenes;

public sealed class AjusteInventarioTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private async Task<InventarioData> EscenarioAsync()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        _app.Db.AddRange(
            new TipoMovimientoInventario
            {
                Codigo = "AJUSTE_POSITIVO", Nombre = "Ajuste positivo", Naturaleza = NaturalezaMovimiento.Entrada
            },
            new TipoMovimientoInventario
            {
                Codigo = "AJUSTE_NEGATIVO", Nombre = "Ajuste negativo", Naturaleza = NaturalezaMovimiento.Salida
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

    private async Task<int> CrearAjusteAsync(InventarioData data, TipoAjusteInventario tipo, decimal cantidad)
    {
        var ajuste = await _app.Get<IAjusteInventarioService>().CrearAsync(new CreateAjusteInventarioRequest
        {
            AlmacenId = data.AlmacenId,
            Tipo = tipo,
            Fecha = DateTime.UtcNow,
            Motivo = "Conteo",
            Detalles = [new AjusteInventarioDetalleRequest { ProductoId = data.ProductoId, Cantidad = cantidad }]
        });
        return ajuste.Id;
    }

    private async Task<decimal> StockAsync() =>
        await _app.Db.Existencias.Select(x => x.Cantidad).SingleAsync();

    [Fact]
    public async Task Confirmar_un_ajuste_negativo_descuenta_y_uno_positivo_suma()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IAjusteInventarioService>();

        var negativo = await service.ConfirmarAsync(await CrearAjusteAsync(data, TipoAjusteInventario.Negativo, 3));
        Assert.Equal(7m, await StockAsync());
        Assert.NotNull(negativo.MovimientoInventarioId);

        await service.ConfirmarAsync(await CrearAjusteAsync(data, TipoAjusteInventario.Positivo, 5));
        Assert.Equal(12m, await StockAsync());
    }

    [Fact]
    public async Task Confirmar_dos_veces_no_mueve_el_stock_dos_veces()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IAjusteInventarioService>();
        var id = await CrearAjusteAsync(data, TipoAjusteInventario.Negativo, 3);
        await service.ConfirmarAsync(id);

        await Assert.ThrowsAsync<ConflictException>(() => service.ConfirmarAsync(id));
        Assert.Equal(7m, await StockAsync());
    }

    [Fact]
    public async Task Un_ajuste_negativo_mayor_al_stock_es_rechazado_y_sigue_en_borrador()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IAjusteInventarioService>();
        var id = await CrearAjusteAsync(data, TipoAjusteInventario.Negativo, 11);

        await Assert.ThrowsAsync<BusinessException>(() => service.ConfirmarAsync(id));

        Assert.Equal(10m, await StockAsync());
        Assert.Equal(EstadoAjusteInventario.Borrador,
            (await _app.Db.AjustesInventario.SingleAsync(x => x.Id == id)).Estado);
    }

    [Fact]
    public async Task Anular_un_ajuste_negativo_devuelve_el_stock()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IAjusteInventarioService>();
        var id = await CrearAjusteAsync(data, TipoAjusteInventario.Negativo, 3);
        var confirmado = await service.ConfirmarAsync(id);

        var anulado = await service.AnularAsync(id, new AnularAjusteInventarioRequest { MotivoAnulacion = "Error de conteo" });

        Assert.Equal(EstadoAjusteInventario.Anulado, anulado.Estado);
        Assert.Equal(10m, await StockAsync());
        Assert.Equal(EstadoMovimientoInventario.Anulado,
            (await _app.Db.MovimientosInventario.SingleAsync(x => x.Id == confirmado.MovimientoInventarioId)).Estado);
    }

    [Fact]
    public async Task Anular_un_ajuste_positivo_quita_el_stock_que_habia_sumado()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IAjusteInventarioService>();
        var id = await CrearAjusteAsync(data, TipoAjusteInventario.Positivo, 5);
        await service.ConfirmarAsync(id);
        Assert.Equal(15m, await StockAsync());

        await service.AnularAsync(id, new AnularAjusteInventarioRequest { MotivoAnulacion = "Error de conteo" });

        Assert.Equal(10m, await StockAsync());
    }

    [Fact]
    public async Task No_se_puede_anular_un_ajuste_positivo_si_ese_stock_ya_fue_consumido()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IAjusteInventarioService>();
        var positivo = await CrearAjusteAsync(data, TipoAjusteInventario.Positivo, 5);
        await service.ConfirmarAsync(positivo);
        await service.ConfirmarAsync(await CrearAjusteAsync(data, TipoAjusteInventario.Negativo, 15));

        await Assert.ThrowsAsync<BusinessException>(() => service.AnularAsync(
            positivo, new AnularAjusteInventarioRequest { MotivoAnulacion = "Error de conteo" }));

        Assert.Equal(0m, await StockAsync());
        Assert.Equal(EstadoAjusteInventario.Confirmado,
            (await _app.Db.AjustesInventario.SingleAsync(x => x.Id == positivo)).Estado);
    }

    [Fact]
    public async Task Anular_dos_veces_no_revierte_dos_veces()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IAjusteInventarioService>();
        var id = await CrearAjusteAsync(data, TipoAjusteInventario.Negativo, 3);
        await service.ConfirmarAsync(id);
        await service.AnularAsync(id, new AnularAjusteInventarioRequest { MotivoAnulacion = "Error de conteo" });

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.AnularAsync(id, new AnularAjusteInventarioRequest { MotivoAnulacion = "Otra vez" }));
        Assert.Equal(10m, await StockAsync());
    }

    [Fact]
    public async Task Un_ajuste_en_borrador_no_se_anula()
    {
        var data = await EscenarioAsync();
        var id = await CrearAjusteAsync(data, TipoAjusteInventario.Negativo, 3);

        await Assert.ThrowsAsync<ConflictException>(() =>
            _app.Get<IAjusteInventarioService>().AnularAsync(
                id, new AnularAjusteInventarioRequest { MotivoAnulacion = "Prueba" }));
    }
}
