using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Enums;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Almacenes;

public sealed class MovimientoInventarioTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static CreateMovimientoInventarioRequest Request(
        InventarioData data,
        int tipoId,
        decimal cantidad,
        decimal? costo = null) => new()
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
                CostoUnitario = costo
            }
        ]
    };

    private async Task<decimal> StockAsync(InventarioData data) =>
        await _app.Db.Existencias
            .Where(x => x.AlmacenId == data.AlmacenId && x.ProductoId == data.ProductoId)
            .Select(x => x.Cantidad)
            .SingleOrDefaultAsync();

    [Fact]
    public async Task Crear_deja_el_movimiento_en_borrador_sin_tocar_el_stock()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var movimiento = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 5m));

        Assert.Equal(EstadoMovimientoInventario.Borrador, movimiento.Estado);
        Assert.False(string.IsNullOrWhiteSpace(movimiento.Numero));
        Assert.Equal(0m, await StockAsync(data));
    }

    [Fact]
    public async Task Crear_sin_detalles_es_rechazado()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var request = Request(data, data.TipoEntradaId, 1, 1m) with { Detalles = [] };

        await Assert.ThrowsAsync<BusinessException>(() => service.CrearAsync(request));
    }

    [Fact]
    public async Task Confirmar_una_entrada_aumenta_el_stock_y_fija_el_costo_promedio()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var creado = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 5m));
        var confirmado = await service.ConfirmarAsync(creado.Id);

        Assert.Equal(EstadoMovimientoInventario.Confirmado, confirmado.Estado);
        Assert.Equal(10m, await StockAsync(data));

        var existencia = await _app.Db.Existencias.SingleAsync();
        Assert.Equal(5m, existencia.CostoPromedio);
    }

    [Fact]
    public async Task Entradas_sucesivas_recalculan_el_costo_promedio_ponderado()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var primera = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 5m));
        await service.ConfirmarAsync(primera.Id);
        var segunda = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 7m));
        await service.ConfirmarAsync(segunda.Id);

        Assert.Equal(20m, await StockAsync(data));
        var existencia = await _app.Db.Existencias.SingleAsync();
        Assert.Equal(6m, existencia.CostoPromedio);
    }

    [Fact]
    public async Task Confirmar_una_salida_descuenta_el_stock()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var entrada = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 5m));
        await service.ConfirmarAsync(entrada.Id);

        var salida = await service.CrearAsync(Request(data, data.TipoSalidaId, 4));
        await service.ConfirmarAsync(salida.Id);

        Assert.Equal(6m, await StockAsync(data));
    }

    [Fact]
    public async Task Una_salida_mayor_al_stock_disponible_es_rechazada_y_no_cambia_el_stock()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var entrada = await service.CrearAsync(Request(data, data.TipoEntradaId, 3, 5m));
        await service.ConfirmarAsync(entrada.Id);

        var salida = await service.CrearAsync(Request(data, data.TipoSalidaId, 4));

        await Assert.ThrowsAsync<BusinessException>(() => service.ConfirmarAsync(salida.Id));
        Assert.Equal(3m, await StockAsync(data));
    }

    [Fact]
    public async Task No_se_puede_confirmar_dos_veces_el_mismo_movimiento()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var creado = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 5m));
        await service.ConfirmarAsync(creado.Id);

        await Assert.ThrowsAsync<ConflictException>(() => service.ConfirmarAsync(creado.Id));
        Assert.Equal(10m, await StockAsync(data));
    }

    [Fact]
    public async Task Anular_una_entrada_confirmada_revierte_el_stock()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var creado = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 5m));
        await service.ConfirmarAsync(creado.Id);

        var anulado = await service.AnularAsync(
            creado.Id,
            new AnularMovimientoInventarioRequest { MotivoAnulacion = "Error de digitación" });

        Assert.Equal(EstadoMovimientoInventario.Anulado, anulado.Estado);
        Assert.Equal(0m, await StockAsync(data));
    }

    [Fact]
    public async Task No_se_puede_anular_una_entrada_si_el_stock_ya_fue_consumido()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var entrada = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 5m));
        await service.ConfirmarAsync(entrada.Id);
        var salida = await service.CrearAsync(Request(data, data.TipoSalidaId, 8));
        await service.ConfirmarAsync(salida.Id);

        await Assert.ThrowsAsync<BusinessException>(() => service.AnularAsync(
            entrada.Id,
            new AnularMovimientoInventarioRequest { MotivoAnulacion = "Prueba" }));

        Assert.Equal(2m, await StockAsync(data));
    }

    [Fact]
    public async Task Un_producto_inexistente_es_rechazado()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var request = Request(data with { ProductoId = 9999 }, data.TipoEntradaId, 1, 1m);

        await Assert.ThrowsAsync<NotFoundException>(() => service.CrearAsync(request));
    }

    private async Task<List<decimal>> SaldosPorPartidaAsync() =>
        await _app.Db.ExistenciasPartidas
            .OrderBy(x => x.PartidaInventarioId)
            .Select(x => x.Cantidad)
            .ToListAsync();

    [Fact]
    public async Task Anular_una_salida_repartida_en_varios_lotes_repone_a_cada_lote_lo_que_le_salio()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var a = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 5m));
        await service.ConfirmarAsync(a.Id);
        var b = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 7m));
        await service.ConfirmarAsync(b.Id);

        // El lote B vence antes, así que FEFO lo consume primero.
        var partidas = await _app.Db.PartidasInventario.OrderBy(x => x.Id).ToListAsync();
        partidas[0].FechaVencimiento = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(60);
        partidas[1].FechaVencimiento = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);
        await _app.Db.SaveChangesAsync();

        var salida = await service.CrearAsync(Request(data, data.TipoSalidaId, 15));
        await service.ConfirmarAsync(salida.Id);

        // B se agota (10) y A aporta 5.
        Assert.Equal([5m, 0m], await SaldosPorPartidaAsync());

        await service.AnularAsync(salida.Id, new AnularMovimientoInventarioRequest { MotivoAnulacion = "Error" });

        Assert.Equal([10m, 10m], await SaldosPorPartidaAsync());
        Assert.Equal(20m, await StockAsync(data));
        Assert.Equal(6m, (await _app.Db.Existencias.SingleAsync()).CostoPromedio);
    }

    [Fact]
    public async Task Anular_una_entrada_recalcula_el_costo_promedio_sin_su_aporte()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var primera = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 5m));
        await service.ConfirmarAsync(primera.Id);
        var segunda = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 7m));
        await service.ConfirmarAsync(segunda.Id);

        await service.AnularAsync(segunda.Id, new AnularMovimientoInventarioRequest { MotivoAnulacion = "Error" });

        Assert.Equal(10m, await StockAsync(data));
        Assert.Equal(5m, (await _app.Db.Existencias.SingleAsync()).CostoPromedio);
        Assert.Equal([10m, 0m], await SaldosPorPartidaAsync());
    }

    [Fact]
    public async Task Anular_la_unica_entrada_deja_el_costo_promedio_en_cero()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var entrada = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 5m));
        await service.ConfirmarAsync(entrada.Id);
        await service.AnularAsync(entrada.Id, new AnularMovimientoInventarioRequest { MotivoAnulacion = "Error" });

        Assert.Equal(0m, (await _app.Db.Existencias.SingleAsync()).CostoPromedio);
    }

    [Fact]
    public async Task No_se_puede_anular_una_entrada_cuya_partida_ya_fue_consumida_aunque_haya_stock_de_otra()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var a = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 5m));
        await service.ConfirmarAsync(a.Id);
        var b = await service.CrearAsync(Request(data, data.TipoEntradaId, 10, 7m));
        await service.ConfirmarAsync(b.Id);

        // Consume por completo la partida A (FEFO sin vencimiento: por orden de creación).
        var salida = await service.CrearAsync(Request(data, data.TipoSalidaId, 10));
        await service.ConfirmarAsync(salida.Id);

        // Hay 10 en total, pero ninguno pertenece a la partida de A.
        await Assert.ThrowsAsync<BusinessException>(() => service.AnularAsync(
            a.Id, new AnularMovimientoInventarioRequest { MotivoAnulacion = "Prueba" }));

        Assert.Equal(10m, await StockAsync(data));
        Assert.Equal([0m, 10m], await SaldosPorPartidaAsync());
    }

    private static CreateMovimientoInventarioRequest EntradaConLote(
        InventarioData data, decimal cantidad, decimal costo, string? lote, DateOnly? vencimiento) =>
        Request(data, data.TipoEntradaId, cantidad, costo) with
        {
            Detalles =
            [
                new MovimientoInventarioDetalleRequest
                {
                    ProductoId = data.ProductoId,
                    Cantidad = cantidad,
                    CostoUnitario = costo,
                    NumeroLote = lote,
                    FechaVencimiento = vencimiento
                }
            ]
        };

    private static DateOnly EnDias(int dias) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(dias);

    [Fact]
    public async Task Una_entrada_con_lote_crea_la_partida_con_su_numero_y_vencimiento()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var creado = await service.CrearAsync(EntradaConLote(data, 10, 5m, "L-001", EnDias(90)));
        var confirmado = await service.ConfirmarAsync(creado.Id);

        var partida = await _app.Db.PartidasInventario.SingleAsync();
        Assert.Equal("L-001", partida.NumeroPartida);
        Assert.Equal(EnDias(90), partida.FechaVencimiento);
        Assert.Equal("L-001", confirmado.Detalles.Single().NumeroLote);
    }

    [Fact]
    public async Task El_mismo_lote_en_dos_entradas_suma_al_mismo_saldo_y_se_anula_por_separado()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var a = await service.CrearAsync(EntradaConLote(data, 10, 5m, "L-001", EnDias(90)));
        await service.ConfirmarAsync(a.Id);
        var b = await service.CrearAsync(EntradaConLote(data, 4, 5m, "L-001", EnDias(90)));
        await service.ConfirmarAsync(b.Id);

        Assert.Single(await _app.Db.PartidasInventario.ToListAsync());
        Assert.Equal([14m], await SaldosPorPartidaAsync());

        await service.AnularAsync(b.Id, new AnularMovimientoInventarioRequest { MotivoAnulacion = "Error" });

        Assert.Equal([10m], await SaldosPorPartidaAsync());
        Assert.Equal(10m, await StockAsync(data));
    }

    [Fact]
    public async Task El_mismo_lote_con_otro_vencimiento_es_rechazado()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var a = await service.CrearAsync(EntradaConLote(data, 10, 5m, "L-001", EnDias(90)));
        await service.ConfirmarAsync(a.Id);
        var b = await service.CrearAsync(EntradaConLote(data, 4, 5m, "L-001", EnDias(120)));

        await Assert.ThrowsAsync<BusinessException>(() => service.ConfirmarAsync(b.Id));
        Assert.Equal(10m, await StockAsync(data));
    }

    [Fact]
    public async Task FEFO_consume_primero_el_lote_que_vence_antes()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var tarde = await service.CrearAsync(EntradaConLote(data, 10, 5m, "TARDE", EnDias(200)));
        await service.ConfirmarAsync(tarde.Id);
        var pronto = await service.CrearAsync(EntradaConLote(data, 10, 5m, "PRONTO", EnDias(20)));
        await service.ConfirmarAsync(pronto.Id);

        var salida = await service.CrearAsync(Request(data, data.TipoSalidaId, 12));
        await service.ConfirmarAsync(salida.Id);

        var saldos = await _app.Db.ExistenciasPartidas
            .Include(x => x.PartidaInventario)
            .ToDictionaryAsync(x => x.PartidaInventario.NumeroPartida!, x => x.Cantidad);
        Assert.Equal(0m, saldos["PRONTO"]);
        Assert.Equal(8m, saldos["TARDE"]);
    }

    [Fact]
    public async Task Un_producto_que_controla_vencimiento_exige_la_fecha_en_la_entrada()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var producto = await _app.Db.Productos.SingleAsync();
        producto.ControlaVencimiento = true;
        await _app.Db.SaveChangesAsync();
        var service = _app.Get<IMovimientoInventarioService>();

        await Assert.ThrowsAsync<BusinessException>(() =>
            service.CrearAsync(EntradaConLote(data, 10, 5m, "L-001", null)));

        var ok = await service.CrearAsync(EntradaConLote(data, 10, 5m, "L-001", EnDias(30)));
        Assert.Equal(EstadoMovimientoInventario.Borrador, ok.Estado);
    }

    [Fact]
    public async Task No_se_acepta_una_entrada_ya_vencida()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        await Assert.ThrowsAsync<BusinessException>(() =>
            service.CrearAsync(EntradaConLote(data, 10, 5m, "L-001", EnDias(-1))));
    }

    [Fact]
    public async Task El_lote_y_vencimiento_no_aplican_a_una_salida()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var request = Request(data, data.TipoSalidaId, 1) with
        {
            Detalles =
            [
                new MovimientoInventarioDetalleRequest
                {
                    ProductoId = data.ProductoId, Cantidad = 1, NumeroLote = "L-001"
                }
            ]
        };

        await Assert.ThrowsAsync<BusinessException>(() => service.CrearAsync(request));
    }

    [Fact]
    public async Task Una_salida_con_dos_detalles_del_mismo_producto_descuenta_ambos_y_se_anula_completa()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var a = await service.CrearAsync(EntradaConLote(data, 5, 5m, "L-A", EnDias(30)));
        await service.ConfirmarAsync(a.Id);
        var b = await service.CrearAsync(EntradaConLote(data, 5, 5m, "L-B", EnDias(60)));
        await service.ConfirmarAsync(b.Id);

        var request = Request(data, data.TipoSalidaId, 4) with
        {
            Detalles =
            [
                new MovimientoInventarioDetalleRequest { ProductoId = data.ProductoId, Cantidad = 4 },
                new MovimientoInventarioDetalleRequest { ProductoId = data.ProductoId, Cantidad = 4 }
            ]
        };
        var salida = await service.CrearAsync(request);
        await service.ConfirmarAsync(salida.Id);

        Assert.Equal(2m, await StockAsync(data));
        // 8 unidades salen por FEFO: L-A (5) se agota y L-B aporta 3.
        Assert.Equal([0m, 2m], await SaldosPorPartidaAsync());

        await service.AnularAsync(salida.Id, new AnularMovimientoInventarioRequest { MotivoAnulacion = "Error" });

        Assert.Equal(10m, await StockAsync(data));
        Assert.Equal([5m, 5m], await SaldosPorPartidaAsync());
    }

    [Fact]
    public async Task Una_salida_con_dos_detalles_que_exceden_el_stock_es_rechazada_completa()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IMovimientoInventarioService>();

        var entrada = await service.CrearAsync(EntradaConLote(data, 6, 5m, "L-A", EnDias(30)));
        await service.ConfirmarAsync(entrada.Id);

        var request = Request(data, data.TipoSalidaId, 4) with
        {
            Detalles =
            [
                new MovimientoInventarioDetalleRequest { ProductoId = data.ProductoId, Cantidad = 4 },
                new MovimientoInventarioDetalleRequest { ProductoId = data.ProductoId, Cantidad = 4 }
            ]
        };
        var salida = await service.CrearAsync(request);

        await Assert.ThrowsAsync<BusinessException>(() => service.ConfirmarAsync(salida.Id));
    }
}
