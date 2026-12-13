using Clinica.Api.Modules.Almacenes.Existencia.Dtos;
using Clinica.Api.Modules.Almacenes.Existencia.Services;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Almacenes;

public sealed class ExistenciaTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static CreateExistenciaRequest Request(InventarioData data) => new()
    {
        AlmacenId = data.AlmacenId,
        ProductoId = data.ProductoId
    };

    [Fact]
    public async Task Crear_registra_la_existencia_vacia()
    {
        var data = await InventarioData.CrearAsync(_app.Db);

        var existencia = await _app.Get<IExistenciaService>().CrearAsync(Request(data));

        Assert.Equal(0m, existencia.Cantidad);
        Assert.Equal(0m, existencia.CantidadReservada);
        Assert.Equal(0m, existencia.CostoPromedio);
        Assert.Equal(data.AlmacenId, existencia.AlmacenId);
    }

    [Fact]
    public async Task Crear_una_combinacion_ya_existente_es_un_conflicto()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IExistenciaService>();
        await service.CrearAsync(Request(data));

        await Assert.ThrowsAsync<ConflictException>(() => service.CrearAsync(Request(data)));
    }

    [Fact]
    public async Task Crear_con_producto_inexistente_es_rechazado()
    {
        var data = await InventarioData.CrearAsync(_app.Db);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _app.Get<IExistenciaService>().CrearAsync(Request(data with { ProductoId = 9999 })));
    }

    [Fact]
    public async Task Una_existencia_eliminada_se_reactiva_vacia()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var service = _app.Get<IExistenciaService>();
        var creada = await service.CrearAsync(Request(data));
        await service.EliminarAsync(creada.Id);

        var reactivada = await service.CrearAsync(Request(data));

        Assert.Equal(creada.Id, reactivada.Id);
        Assert.Equal(0m, reactivada.Cantidad);
    }

    [Fact]
    public async Task No_se_elimina_una_existencia_con_stock()
    {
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
                    { ProductoId = data.ProductoId, Cantidad = 3, CostoUnitario = 5m }
            ]
        });
        await movimientos.ConfirmarAsync(entrada.Id);
        var existenciaId = await _app.Db.Existencias.Select(x => x.Id).SingleAsync();

        await Assert.ThrowsAsync<ConflictException>(() =>
            _app.Get<IExistenciaService>().EliminarAsync(existenciaId));
    }
}
