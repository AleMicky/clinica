using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Entity;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Enums;
using Clinica.Api.Modules.Compras.OrdenCompra.Entity;
using Clinica.Api.Modules.Compras.OrdenCompra.Enums;
using Clinica.Api.Modules.Compras.Proveedor.Entity;
using Clinica.Api.Modules.Compras.RecepcionCompra.Dtos;
using Clinica.Api.Modules.Compras.RecepcionCompra.Enums;
using Clinica.Api.Modules.Compras.RecepcionCompra.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Compras;

public sealed class RecepcionCompraTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private sealed record Escenario(
        InventarioData Inventario,
        int OrdenId,
        int OrdenDetalleId);

    /// <summary>Orden de compra de 10 unidades a 5.00 y el tipo de movimiento de recepción.</summary>
    private async Task<Escenario> CrearEscenarioAsync(
        EstadoOrdenCompra estado = EstadoOrdenCompra.EnviadaProveedor)
    {
        var db = _app.Db;
        var inventario = await InventarioData.CrearAsync(db);

        db.TiposMovimientoInventario.Add(new TipoMovimientoInventario
        {
            Codigo = "RECEPCION_COMPRA",
            Nombre = "Recepción de compra",
            Naturaleza = NaturalezaMovimiento.Entrada
        });

        var proveedor = new Proveedor { Codigo = "PROV-01", RazonSocial = "Droguería Central" };
        db.Proveedores.Add(proveedor);
        await db.SaveChangesAsync();

        var orden = new OrdenCompra
        {
            Numero = "OC-000001",
            ProveedorId = proveedor.Id,
            AlmacenId = inventario.AlmacenId,
            Fecha = DateTime.UtcNow,
            Estado = estado,
            Detalles =
            [
                new OrdenCompraDetalle
                {
                    ProductoId = inventario.ProductoId,
                    Cantidad = 10m,
                    PrecioUnitario = 5m,
                    Subtotal = 50m
                }
            ]
        };
        db.OrdenesCompra.Add(orden);
        await db.SaveChangesAsync();

        return new Escenario(inventario, orden.Id, orden.Detalles.Single().Id);
    }

    private static CreateRecepcionCompraRequest Recepcion(Escenario e, decimal cantidad, decimal precio = 5m) => new()
    {
        OrdenCompraId = e.OrdenId,
        AlmacenId = e.Inventario.AlmacenId,
        FechaRecepcion = DateTime.UtcNow,
        Detalles =
        [
            new RecepcionCompraDetalleRequest
            {
                OrdenCompraDetalleId = e.OrdenDetalleId,
                CantidadRecibida = cantidad,
                PrecioUnitario = precio
            }
        ]
    };

    private async Task<decimal> StockAsync(Escenario e) =>
        await _app.Db.Existencias
            .Where(x => x.AlmacenId == e.Inventario.AlmacenId && x.ProductoId == e.Inventario.ProductoId)
            .Select(x => x.Cantidad)
            .SingleOrDefaultAsync();

    private async Task<EstadoOrdenCompra> EstadoOrdenAsync(Escenario e)
    {
        _app.Db.ChangeTracker.Clear();
        return await _app.Db.OrdenesCompra
            .Where(x => x.Id == e.OrdenId)
            .Select(x => x.Estado)
            .SingleAsync();
    }

    [Fact]
    public async Task Crear_deja_la_recepcion_en_borrador_sin_mover_stock()
    {
        var e = await CrearEscenarioAsync();
        var service = _app.Get<IRecepcionCompraService>();

        var recepcion = await service.CrearAsync(Recepcion(e, 10));

        Assert.Equal(EstadoRecepcionCompra.Borrador, recepcion.Estado);
        Assert.Equal(0m, await StockAsync(e));
    }

    [Fact]
    public async Task Confirmar_ingresa_el_stock_y_enlaza_el_movimiento_de_inventario()
    {
        var e = await CrearEscenarioAsync();
        var service = _app.Get<IRecepcionCompraService>();

        var creada = await service.CrearAsync(Recepcion(e, 10));
        var confirmada = await service.ConfirmarAsync(creada.Id);

        Assert.Equal(EstadoRecepcionCompra.Confirmada, confirmada.Estado);
        Assert.NotNull(confirmada.MovimientoInventarioId);
        Assert.Equal(10m, await StockAsync(e));
        Assert.Equal(EstadoOrdenCompra.Recibida, await EstadoOrdenAsync(e));
    }

    [Fact]
    public async Task Una_recepcion_parcial_deja_la_orden_parcialmente_recibida_y_la_segunda_la_completa()
    {
        var e = await CrearEscenarioAsync();
        var service = _app.Get<IRecepcionCompraService>();

        var primera = await service.CrearAsync(Recepcion(e, 4));
        await service.ConfirmarAsync(primera.Id);
        Assert.Equal(EstadoOrdenCompra.ParcialmenteRecibida, await EstadoOrdenAsync(e));

        var segunda = await service.CrearAsync(Recepcion(e, 6));
        await service.ConfirmarAsync(segunda.Id);

        Assert.Equal(EstadoOrdenCompra.Recibida, await EstadoOrdenAsync(e));
        Assert.Equal(10m, await StockAsync(e));
    }

    [Fact]
    public async Task No_se_puede_recibir_mas_de_lo_pendiente_en_la_orden()
    {
        var e = await CrearEscenarioAsync();
        var service = _app.Get<IRecepcionCompraService>();

        await Assert.ThrowsAsync<BusinessException>(() => service.CrearAsync(Recepcion(e, 11)));
    }

    [Fact]
    public async Task No_se_puede_recibir_contra_una_orden_en_borrador()
    {
        var e = await CrearEscenarioAsync(EstadoOrdenCompra.Borrador);
        var service = _app.Get<IRecepcionCompraService>();

        await Assert.ThrowsAsync<ConflictException>(() => service.CrearAsync(Recepcion(e, 5)));
    }

    [Fact]
    public async Task No_se_puede_confirmar_dos_veces_la_misma_recepcion()
    {
        var e = await CrearEscenarioAsync();
        var service = _app.Get<IRecepcionCompraService>();

        var creada = await service.CrearAsync(Recepcion(e, 10));
        await service.ConfirmarAsync(creada.Id);

        await Assert.ThrowsAsync<ConflictException>(() => service.ConfirmarAsync(creada.Id));
        Assert.Equal(10m, await StockAsync(e));
    }

    [Fact]
    public async Task Anular_una_recepcion_confirmada_revierte_el_stock_y_reabre_la_orden()
    {
        var e = await CrearEscenarioAsync();
        var service = _app.Get<IRecepcionCompraService>();

        var creada = await service.CrearAsync(Recepcion(e, 10));
        await service.ConfirmarAsync(creada.Id);

        var anulada = await service.AnularAsync(
            creada.Id,
            new AnularRecepcionCompraRequest { MotivoAnulacion = "Mercadería equivocada" });

        Assert.Equal(EstadoRecepcionCompra.Anulada, anulada.Estado);
        Assert.Equal(0m, await StockAsync(e));
        Assert.Equal(EstadoOrdenCompra.EnviadaProveedor, await EstadoOrdenAsync(e));
    }

    [Fact]
    public async Task No_se_puede_anular_una_recepcion_en_borrador()
    {
        var e = await CrearEscenarioAsync();
        var service = _app.Get<IRecepcionCompraService>();

        var creada = await service.CrearAsync(Recepcion(e, 10));

        await Assert.ThrowsAsync<ConflictException>(() => service.AnularAsync(
            creada.Id,
            new AnularRecepcionCompraRequest { MotivoAnulacion = "Prueba" }));
    }

    private static CreateRecepcionCompraRequest RecepcionConLote(
        Escenario e, decimal cantidad, string? lote, DateOnly? vencimiento) =>
        Recepcion(e, cantidad) with
        {
            Detalles =
            [
                new RecepcionCompraDetalleRequest
                {
                    OrdenCompraDetalleId = e.OrdenDetalleId,
                    CantidadRecibida = cantidad,
                    PrecioUnitario = 5m,
                    NumeroLote = lote,
                    FechaVencimiento = vencimiento
                }
            ]
        };

    private static DateOnly EnDias(int dias) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(dias);

    [Fact]
    public async Task Confirmar_con_lote_y_vencimiento_crea_la_partida_con_esos_datos()
    {
        var e = await CrearEscenarioAsync();
        var service = _app.Get<IRecepcionCompraService>();

        var creada = await service.CrearAsync(RecepcionConLote(e, 10, "L-2026-01", EnDias(180)));
        var confirmada = await service.ConfirmarAsync(creada.Id);

        var partida = await _app.Db.PartidasInventario.SingleAsync();
        Assert.Equal("L-2026-01", partida.NumeroPartida);
        Assert.Equal(EnDias(180), partida.FechaVencimiento);
        Assert.Equal("L-2026-01", confirmada.Detalles.Single().NumeroLote);
        Assert.Equal(EnDias(180), confirmada.Detalles.Single().FechaVencimiento);
    }

    [Fact]
    public async Task Un_producto_que_controla_vencimiento_exige_la_fecha_al_recibir()
    {
        var e = await CrearEscenarioAsync();
        var producto = await _app.Db.Productos.SingleAsync();
        producto.ControlaVencimiento = true;
        await _app.Db.SaveChangesAsync();
        var service = _app.Get<IRecepcionCompraService>();

        await Assert.ThrowsAsync<BusinessException>(() =>
            service.CrearAsync(RecepcionConLote(e, 10, "L-1", null)));

        var ok = await service.CrearAsync(RecepcionConLote(e, 10, "L-1", EnDias(30)));
        Assert.Equal(EstadoRecepcionCompra.Borrador, ok.Estado);
    }

    [Fact]
    public async Task Un_borrador_sin_fecha_de_producto_que_controla_vencimiento_no_se_confirma()
    {
        var e = await CrearEscenarioAsync();
        var service = _app.Get<IRecepcionCompraService>();
        // Borrador creado antes de que el producto controlara vencimiento.
        var creada = await service.CrearAsync(Recepcion(e, 10));
        var producto = await _app.Db.Productos.SingleAsync();
        producto.ControlaVencimiento = true;
        await _app.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<BusinessException>(() => service.ConfirmarAsync(creada.Id));
        Assert.Equal(0m, await StockAsync(e));
    }

    [Fact]
    public async Task No_se_recibe_mercaderia_ya_vencida()
    {
        var e = await CrearEscenarioAsync();

        await Assert.ThrowsAsync<BusinessException>(() =>
            _app.Get<IRecepcionCompraService>().CrearAsync(RecepcionConLote(e, 10, "L-1", EnDias(-1))));
    }

    [Fact]
    public async Task Anular_la_recepcion_con_lote_quita_su_stock_de_la_partida()
    {
        var e = await CrearEscenarioAsync();
        var service = _app.Get<IRecepcionCompraService>();
        var creada = await service.CrearAsync(RecepcionConLote(e, 10, "L-2026-01", EnDias(180)));
        await service.ConfirmarAsync(creada.Id);

        await service.AnularAsync(creada.Id, new AnularRecepcionCompraRequest { MotivoAnulacion = "Devuelto" });

        Assert.Equal(0m, await StockAsync(e));
        Assert.Equal(0m, await _app.Db.ExistenciasPartidas.Select(x => x.Cantidad).SingleAsync());
    }
}
