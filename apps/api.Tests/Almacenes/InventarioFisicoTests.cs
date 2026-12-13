using Clinica.Api.Modules.Almacenes.InventarioFisico.Dtos;
using Clinica.Api.Modules.Almacenes.InventarioFisico.Enums;
using Clinica.Api.Modules.Almacenes.InventarioFisico.Services;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Enums;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Entity;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Enums;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Almacenes;

/// <summary>
/// Fijan el comportamiento actual del inventario físico (conteo, cierre y ajuste de stock)
/// para poder reorganizar el servicio sin cambiar sus reglas.
/// </summary>
public sealed class InventarioFisicoTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    /// <summary>Almacén con 10 unidades y los tipos de ajuste de inventario físico configurados.</summary>
    private async Task<InventarioData> EscenarioAsync(bool conTiposDeAjuste = true)
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        if (conTiposDeAjuste)
        {
            _app.Db.AddRange(
                new TipoMovimientoInventario
                {
                    Codigo = "AJUSTE_INV_ENTRADA", Nombre = "Ajuste inventario (entrada)",
                    Naturaleza = NaturalezaMovimiento.Entrada
                },
                new TipoMovimientoInventario
                {
                    Codigo = "AJUSTE_INV_SALIDA", Nombre = "Ajuste inventario (salida)",
                    Naturaleza = NaturalezaMovimiento.Salida
                });
            await _app.Db.SaveChangesAsync();
        }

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

    private static CreateInventarioFisicoRequest Request(InventarioData data,
        decimal sistema = 10, decimal? contada = null) => new()
    {
        AlmacenId = data.AlmacenId,
        FechaInicio = DateTime.UtcNow,
        Detalles =
        [
            new InventarioFisicoDetalleRequest
            {
                ProductoId = data.ProductoId,
                CantidadSistema = sistema,
                CantidadContada = contada
            }
        ]
    };

    private async Task<decimal> StockAsync() =>
        await _app.Db.Existencias.Select(x => x.Cantidad).SingleAsync();

    /// <summary>Crea el inventario, inicia el conteo y registra la cantidad contada.</summary>
    private async Task<int> InventarioContadoAsync(InventarioData data, decimal contada, decimal sistema = 10)
    {
        var service = _app.Get<IInventarioFisicoService>();
        var inventario = await service.CrearAsync(Request(data, sistema));
        await service.IniciarConteoAsync(inventario.Id);
        await service.RegistrarConteoAsync(inventario.Id, new RegistrarConteoInventarioFisicoRequest
        {
            Conteo = [new InventarioFisicoConteoDetalleRequest
                { DetalleId = inventario.Detalles.Single().Id, CantidadContada = contada }]
        });
        return inventario.Id;
    }

    [Fact]
    public async Task Crear_deja_el_inventario_en_borrador_con_numero_y_sin_tocar_el_stock()
    {
        var data = await EscenarioAsync();

        var inventario = await _app.Get<IInventarioFisicoService>().CrearAsync(Request(data));

        Assert.Equal(EstadoInventarioFisico.Borrador, inventario.Estado);
        Assert.False(string.IsNullOrWhiteSpace(inventario.Numero));
        Assert.Equal("Almacén central", inventario.AlmacenNombre);
        Assert.Equal(10m, await StockAsync());
    }

    [Fact]
    public async Task Crear_sin_detalles_es_rechazado()
    {
        var data = await EscenarioAsync();

        await Assert.ThrowsAsync<BusinessException>(() =>
            _app.Get<IInventarioFisicoService>().CrearAsync(Request(data) with { Detalles = [] }));
    }

    [Fact]
    public async Task Crear_con_almacen_o_producto_inexistente_es_rechazado()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IInventarioFisicoService>();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.CrearAsync(Request(data) with { AlmacenId = 9999 }));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.CrearAsync(Request(data with { ProductoId = 9999 })));
    }

    [Fact]
    public async Task Un_producto_repetido_en_el_inventario_es_un_conflicto()
    {
        var data = await EscenarioAsync();
        var detalle = new InventarioFisicoDetalleRequest { ProductoId = data.ProductoId, CantidadSistema = 10 };

        await Assert.ThrowsAsync<ConflictException>(() =>
            _app.Get<IInventarioFisicoService>().CrearAsync(Request(data) with { Detalles = [detalle, detalle] }));
    }

    [Fact]
    public async Task Las_cantidades_negativas_son_rechazadas()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IInventarioFisicoService>();

        await Assert.ThrowsAsync<BusinessException>(() => service.CrearAsync(Request(data, sistema: -1)));
        await Assert.ThrowsAsync<BusinessException>(() => service.CrearAsync(Request(data, contada: -1)));
    }

    [Fact]
    public async Task El_conteo_solo_se_registra_con_el_inventario_en_conteo()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IInventarioFisicoService>();
        var inventario = await service.CrearAsync(Request(data));
        var conteo = new RegistrarConteoInventarioFisicoRequest
        {
            Conteo = [new InventarioFisicoConteoDetalleRequest
                { DetalleId = inventario.Detalles.Single().Id, CantidadContada = 9 }]
        };

        await Assert.ThrowsAsync<ConflictException>(() => service.RegistrarConteoAsync(inventario.Id, conteo));

        await service.IniciarConteoAsync(inventario.Id);
        var contado = await service.RegistrarConteoAsync(inventario.Id, conteo);

        Assert.Equal(EstadoInventarioFisico.EnConteo, contado.Estado);
        Assert.Equal(9m, contado.Detalles.Single().CantidadContada);
        Assert.Equal(-1m, contado.Detalles.Single().Diferencia);
    }

    [Fact]
    public async Task Registrar_el_conteo_de_un_detalle_ajeno_es_rechazado()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IInventarioFisicoService>();
        var inventario = await service.CrearAsync(Request(data));
        await service.IniciarConteoAsync(inventario.Id);

        await Assert.ThrowsAsync<NotFoundException>(() => service.RegistrarConteoAsync(inventario.Id,
            new RegistrarConteoInventarioFisicoRequest
            {
                Conteo = [new InventarioFisicoConteoDetalleRequest { DetalleId = 9999, CantidadContada = 1 }]
            }));
    }

    [Fact]
    public async Task Cerrar_con_un_sobrante_suma_al_stock_y_crea_el_movimiento_de_ajuste_positivo()
    {
        var data = await EscenarioAsync();
        var id = await InventarioContadoAsync(data, contada: 14);

        var cerrado = await _app.Get<IInventarioFisicoService>().CerrarAsync(id);

        Assert.Equal(EstadoInventarioFisico.Cerrado, cerrado.Estado);
        Assert.NotNull(cerrado.FechaCierre);
        Assert.Equal(14m, await StockAsync());
        Assert.NotNull(cerrado.MovimientoAjustePositivoId);
        Assert.Null(cerrado.MovimientoAjusteNegativoId);
        var movimiento = await _app.Db.MovimientosInventario
            .Include(x => x.Detalles)
            .SingleAsync(x => x.Id == cerrado.MovimientoAjustePositivoId);
        Assert.Equal(EstadoMovimientoInventario.Confirmado, movimiento.Estado);
        Assert.True(movimiento.EsIntegrado);
        Assert.Equal("InventarioFisico", movimiento.ReferenciaTipo);
        Assert.Equal(id, movimiento.ReferenciaId);
        Assert.Equal(4m, movimiento.Detalles.Single().Cantidad);
    }

    [Fact]
    public async Task Cerrar_con_un_faltante_descuenta_del_stock_y_crea_el_movimiento_de_ajuste_negativo()
    {
        var data = await EscenarioAsync();
        var id = await InventarioContadoAsync(data, contada: 7);

        var cerrado = await _app.Get<IInventarioFisicoService>().CerrarAsync(id);

        Assert.Equal(7m, await StockAsync());
        Assert.Null(cerrado.MovimientoAjustePositivoId);
        Assert.NotNull(cerrado.MovimientoAjusteNegativoId);
        var movimiento = await _app.Db.MovimientosInventario
            .Include(x => x.Detalles)
            .SingleAsync(x => x.Id == cerrado.MovimientoAjusteNegativoId);
        Assert.Equal(3m, movimiento.Detalles.Single().Cantidad);
    }

    [Fact]
    public async Task Cerrar_con_un_sobrante_deja_las_partidas_coherentes_con_la_existencia_y_conserva_el_costo()
    {
        var data = await EscenarioAsync();
        var id = await InventarioContadoAsync(data, contada: 14);

        await _app.Get<IInventarioFisicoService>().CerrarAsync(id);

        var existencia = await _app.Db.Existencias.SingleAsync();
        var enPartidas = await _app.Db.ExistenciasPartidas.SumAsync(x => x.Cantidad);
        Assert.Equal(14m, existencia.Cantidad);
        Assert.Equal(existencia.Cantidad, enPartidas);
        Assert.Equal(5m, existencia.CostoPromedio);
    }

    [Fact]
    public async Task Cerrar_con_un_faltante_descuenta_tambien_de_las_partidas_y_deja_traza()
    {
        var data = await EscenarioAsync();
        var id = await InventarioContadoAsync(data, contada: 7);

        var cerrado = await _app.Get<IInventarioFisicoService>().CerrarAsync(id);

        var existencia = await _app.Db.Existencias.SingleAsync();
        Assert.Equal(7m, existencia.Cantidad);
        Assert.Equal(7m, await _app.Db.ExistenciasPartidas.SumAsync(x => x.Cantidad));
        // Una traza para la entrada inicial y otra para la salida del ajuste.
        Assert.Equal(2, await _app.Db.MovimientosInventarioPartidas.CountAsync());
        Assert.NotNull(cerrado.MovimientoAjusteNegativoId);
    }

    [Fact]
    public async Task Un_ajuste_de_cierre_puede_revertirse_anulando_su_movimiento()
    {
        var data = await EscenarioAsync();
        var id = await InventarioContadoAsync(data, contada: 14);
        var cerrado = await _app.Get<IInventarioFisicoService>().CerrarAsync(id);

        await _app.Get<IMovimientoInventarioService>().AnularAsync(cerrado.MovimientoAjustePositivoId!.Value,
            new AnularMovimientoInventarioRequest { MotivoAnulacion = "Conteo erróneo" });

        Assert.Equal(10m, await StockAsync());
        Assert.Equal(10m, await _app.Db.ExistenciasPartidas.SumAsync(x => x.Cantidad));
    }

    [Fact]
    public async Task Cerrar_sin_diferencias_no_mueve_el_stock_ni_crea_movimientos()
    {
        var data = await EscenarioAsync();
        var id = await InventarioContadoAsync(data, contada: 10);

        var cerrado = await _app.Get<IInventarioFisicoService>().CerrarAsync(id);

        Assert.Equal(EstadoInventarioFisico.Cerrado, cerrado.Estado);
        Assert.Equal(10m, await StockAsync());
        Assert.Null(cerrado.MovimientoAjustePositivoId);
        Assert.Null(cerrado.MovimientoAjusteNegativoId);
    }

    [Fact]
    public async Task Cerrar_exige_que_todos_los_detalles_esten_contados()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IInventarioFisicoService>();
        var inventario = await service.CrearAsync(Request(data));
        await service.IniciarConteoAsync(inventario.Id);

        await Assert.ThrowsAsync<BusinessException>(() => service.CerrarAsync(inventario.Id));
        Assert.Equal(10m, await StockAsync());
    }

    [Fact]
    public async Task Cerrar_dos_veces_es_un_conflicto_y_no_ajusta_dos_veces()
    {
        var data = await EscenarioAsync();
        var id = await InventarioContadoAsync(data, contada: 14);
        var service = _app.Get<IInventarioFisicoService>();
        await service.CerrarAsync(id);

        await Assert.ThrowsAsync<ConflictException>(() => service.CerrarAsync(id));
        Assert.Equal(14m, await StockAsync());
    }

    [Fact]
    public async Task Cerrar_con_diferencias_exige_que_este_configurado_el_tipo_de_ajuste()
    {
        var data = await EscenarioAsync(conTiposDeAjuste: false);
        var id = await InventarioContadoAsync(data, contada: 14);

        await Assert.ThrowsAsync<BusinessException>(() => _app.Get<IInventarioFisicoService>().CerrarAsync(id));
        Assert.Equal(10m, await StockAsync());
    }

    [Fact]
    public async Task Un_faltante_que_deja_el_stock_negativo_es_rechazado()
    {
        var data = await EscenarioAsync();
        // El sistema creía tener 20 y se cuentan 0: la diferencia (-20) supera las 10 que hay.
        var id = await InventarioContadoAsync(data, contada: 0, sistema: 20);

        await Assert.ThrowsAsync<BusinessException>(() => _app.Get<IInventarioFisicoService>().CerrarAsync(id));
        Assert.Equal(10m, await StockAsync());
    }

    [Fact]
    public async Task Anular_un_inventario_abierto_cambia_su_estado_y_guarda_el_motivo()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IInventarioFisicoService>();
        var inventario = await service.CrearAsync(Request(data));

        var anulado = await service.AnularAsync(inventario.Id,
            new AnularInventarioFisicoRequest { MotivoAnulacion = "Conteo cancelado" });

        Assert.Equal(EstadoInventarioFisico.Anulado, anulado.Estado);
        Assert.Equal("Conteo cancelado", anulado.Observacion);
        await Assert.ThrowsAsync<ConflictException>(() => service.AnularAsync(inventario.Id,
            new AnularInventarioFisicoRequest { MotivoAnulacion = "Otra vez" }));
    }

    [Fact]
    public async Task Un_inventario_cerrado_no_se_anula_ni_uno_anulado_se_cierra()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IInventarioFisicoService>();
        var cerrado = await InventarioContadoAsync(data, contada: 10);
        await service.CerrarAsync(cerrado);

        await Assert.ThrowsAsync<ConflictException>(() => service.AnularAsync(cerrado,
            new AnularInventarioFisicoRequest { MotivoAnulacion = "Tarde" }));

        var otro = await service.CrearAsync(Request(data));
        await service.AnularAsync(otro.Id, new AnularInventarioFisicoRequest { MotivoAnulacion = "No va" });
        await Assert.ThrowsAsync<ConflictException>(() => service.CerrarAsync(otro.Id));
    }

    [Fact]
    public async Task Solo_se_edita_y_elimina_un_inventario_en_borrador()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IInventarioFisicoService>();
        var inventario = await service.CrearAsync(Request(data));
        await service.IniciarConteoAsync(inventario.Id);

        await Assert.ThrowsAsync<ConflictException>(() => service.EliminarAsync(inventario.Id));
        await Assert.ThrowsAsync<ConflictException>(() => service.ActualizarAsync(inventario.Id,
            new UpdateInventarioFisicoRequest
            {
                AlmacenId = data.AlmacenId, FechaInicio = DateTime.UtcNow, Detalles = Request(data).Detalles
            }));
    }

    [Fact]
    public async Task Listar_filtra_por_almacen_y_estado()
    {
        var data = await EscenarioAsync();
        var service = _app.Get<IInventarioFisicoService>();
        var a = await service.CrearAsync(Request(data));
        await service.CrearAsync(Request(data));
        await service.IniciarConteoAsync(a.Id);

        var enConteo = await service.ListarAsync(data.AlmacenId, EstadoInventarioFisico.EnConteo, null,
            new Clinica.Api.Shared.Pagination.PaginationRequest());
        var otroAlmacen = await service.ListarAsync(data.AlmacenId + 99, null, null,
            new Clinica.Api.Shared.Pagination.PaginationRequest());

        Assert.Single(enConteo.Items);
        Assert.Empty(otroAlmacen.Items);
    }
}
