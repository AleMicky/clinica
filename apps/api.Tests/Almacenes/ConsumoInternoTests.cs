using Clinica.Api.Modules.Almacenes.ConsumoInterno.Dtos;
using Clinica.Api.Modules.Almacenes.ConsumoInterno.Enums;
using Clinica.Api.Modules.Almacenes.ConsumoInterno.Services;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Enums;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Entity;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Enums;
using Clinica.Api.Modules.RecursosHumanos.Area.Entity;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Almacenes;

public sealed class ConsumoInternoTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    /// <summary>Inventario con 10 unidades en stock y los datos que el consumo necesita.</summary>
    private async Task<(InventarioData Data, int AreaId)> EscenarioAsync()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var area = new Area { Codigo = "URG", Nombre = "Urgencias", TipoAreaId = 1 };
        _app.Db.AddRange(area, new TipoMovimientoInventario
        {
            Codigo = "CONSUMO", Nombre = "Consumo interno", Naturaleza = NaturalezaMovimiento.Salida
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
        return (data, area.Id);
    }

    private async Task<int> CrearConsumoAsync(InventarioData data, int areaId, decimal cantidad)
    {
        var consumo = await _app.Get<IConsumoInternoService>().CrearAsync(new CreateConsumoInternoRequest
        {
            Numero = $"CI-{Guid.NewGuid().ToString("N")[..6]}",
            AlmacenId = data.AlmacenId,
            AreaId = areaId,
            Fecha = DateTime.UtcNow,
            Observacion = "Reposición de botiquín",
            Detalles = [new ConsumoInternoDetalleRequest { ProductoId = data.ProductoId, Cantidad = cantidad }]
        });
        return consumo.Id;
    }

    private async Task<decimal> StockAsync() =>
        await _app.Db.Existencias.Select(x => x.Cantidad).SingleAsync();

    [Fact]
    public async Task Confirmar_descuenta_el_stock_y_guarda_el_vinculo_con_el_movimiento()
    {
        var (data, areaId) = await EscenarioAsync();
        var service = _app.Get<IConsumoInternoService>();
        var id = await CrearConsumoAsync(data, areaId, 4);

        var confirmado = await service.ConfirmarAsync(id);

        Assert.Equal(EstadoConsumoInterno.Confirmado, confirmado.Estado);
        Assert.Equal(6m, await StockAsync());
        Assert.NotNull(confirmado.MovimientoInventarioId);
        var movimiento = await _app.Db.MovimientosInventario
            .SingleAsync(x => x.Id == confirmado.MovimientoInventarioId);
        Assert.Equal(EstadoMovimientoInventario.Confirmado, movimiento.Estado);
        Assert.Equal(id, movimiento.ReferenciaId);
    }

    [Fact]
    public async Task Confirmar_dos_veces_no_descuenta_dos_veces()
    {
        var (data, areaId) = await EscenarioAsync();
        var service = _app.Get<IConsumoInternoService>();
        var id = await CrearConsumoAsync(data, areaId, 4);
        await service.ConfirmarAsync(id);

        await Assert.ThrowsAsync<ConflictException>(() => service.ConfirmarAsync(id));
        Assert.Equal(6m, await StockAsync());
    }

    [Fact]
    public async Task Confirmar_sin_stock_suficiente_es_rechazado_y_el_consumo_sigue_en_borrador()
    {
        var (data, areaId) = await EscenarioAsync();
        var service = _app.Get<IConsumoInternoService>();
        var id = await CrearConsumoAsync(data, areaId, 11);

        await Assert.ThrowsAsync<BusinessException>(() => service.ConfirmarAsync(id));

        Assert.Equal(10m, await StockAsync());
        Assert.Equal(EstadoConsumoInterno.Borrador,
            (await _app.Db.ConsumosInterno.SingleAsync(x => x.Id == id)).Estado);
    }

    [Fact]
    public async Task Anular_un_consumo_confirmado_devuelve_el_stock_y_anula_el_movimiento()
    {
        var (data, areaId) = await EscenarioAsync();
        var service = _app.Get<IConsumoInternoService>();
        var id = await CrearConsumoAsync(data, areaId, 4);
        var confirmado = await service.ConfirmarAsync(id);

        var anulado = await service.AnularAsync(id, new AnularConsumoInternoRequest { MotivoAnulacion = "Error de carga" });

        Assert.Equal(EstadoConsumoInterno.Anulado, anulado.Estado);
        Assert.Equal(10m, await StockAsync());
        var movimiento = await _app.Db.MovimientosInventario
            .SingleAsync(x => x.Id == confirmado.MovimientoInventarioId);
        Assert.Equal(EstadoMovimientoInventario.Anulado, movimiento.Estado);
    }

    [Fact]
    public async Task Anular_conserva_la_observacion_original_y_agrega_el_motivo()
    {
        var (data, areaId) = await EscenarioAsync();
        var service = _app.Get<IConsumoInternoService>();
        var id = await CrearConsumoAsync(data, areaId, 4);
        await service.ConfirmarAsync(id);

        var anulado = await service.AnularAsync(id, new AnularConsumoInternoRequest { MotivoAnulacion = "Error de carga" });

        Assert.Contains("Reposición de botiquín", anulado.Observacion);
        Assert.Contains("Error de carga", anulado.Observacion);
    }

    [Fact]
    public async Task Anular_dos_veces_no_devuelve_el_stock_dos_veces()
    {
        var (data, areaId) = await EscenarioAsync();
        var service = _app.Get<IConsumoInternoService>();
        var id = await CrearConsumoAsync(data, areaId, 4);
        await service.ConfirmarAsync(id);
        await service.AnularAsync(id, new AnularConsumoInternoRequest { MotivoAnulacion = "Error de carga" });

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.AnularAsync(id, new AnularConsumoInternoRequest { MotivoAnulacion = "Otra vez" }));
        Assert.Equal(10m, await StockAsync());
    }

    [Fact]
    public async Task Un_consumo_confirmado_sin_vinculo_guardado_se_anula_por_su_referencia()
    {
        var (data, areaId) = await EscenarioAsync();
        var service = _app.Get<IConsumoInternoService>();
        var id = await CrearConsumoAsync(data, areaId, 4);
        await service.ConfirmarAsync(id);

        // Datos anteriores a que la confirmación guardara el vínculo.
        var consumo = await _app.Db.ConsumosInterno.SingleAsync(x => x.Id == id);
        consumo.MovimientoInventarioId = null;
        await _app.Db.SaveChangesAsync();

        await service.AnularAsync(id, new AnularConsumoInternoRequest { MotivoAnulacion = "Error de carga" });

        Assert.Equal(10m, await StockAsync());
    }

    [Fact]
    public async Task Un_consumo_en_borrador_no_se_anula()
    {
        var (data, areaId) = await EscenarioAsync();
        var id = await CrearConsumoAsync(data, areaId, 4);

        await Assert.ThrowsAsync<ConflictException>(() =>
            _app.Get<IConsumoInternoService>().AnularAsync(
                id, new AnularConsumoInternoRequest { MotivoAnulacion = "Prueba" }));
    }
}
