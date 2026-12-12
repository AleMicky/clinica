using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.Farmacia.Dispensacion.Dtos;
using Clinica.Api.Modules.Farmacia.Dispensacion.Enums;
using Clinica.Api.Modules.Farmacia.Dispensacion.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Tests.Infrastructure;

namespace Clinica.Api.Tests.Farmacia;

/// <summary>Listado, detalle, métricas y stock disponible para dispensar.</summary>
public sealed class DispensacionConsultasTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private IDispensacionService Dispensaciones => _app.Get<IDispensacionService>();
    private IDispensacionConsultaService Consultas => _app.Get<IDispensacionConsultaService>();

    private static readonly PaginationRequest Pagina = new() { Page = 1, PageSize = 20 };

    private async Task<InventarioData> CrearStockAsync(decimal cantidad = 10m)
    {
        await MaestrosData.SembrarAsync(_app);
        var data = await InventarioData.CrearAsync(_app.Db);
        // El listado de stock une el producto con su categoría y unidad de medida.
        _app.Db.CategoriasProducto.Add(new() { Codigo = "MED", Nombre = "Medicamentos" });
        _app.Db.UnidadesMedida.Add(new() { Codigo = "UND", Nombre = "Unidad" });
        await _app.Db.SaveChangesAsync();
        var movimientos = _app.Get<IMovimientoInventarioService>();
        var entrada = await movimientos.CrearAsync(new CreateMovimientoInventarioRequest
        {
            TipoMovimientoInventarioId = data.TipoEntradaId,
            AlmacenId = data.AlmacenId,
            FechaMovimiento = DateTime.UtcNow,
            Detalles = [new MovimientoInventarioDetalleRequest { ProductoId = data.ProductoId, Cantidad = cantidad, CostoUnitario = 2m }]
        });
        await movimientos.ConfirmarAsync(entrada.Id);
        return data;
    }

    private static CreateDispensacionRequest Request(InventarioData data, decimal cantidad, string cliente = "Cliente de mostrador") => new()
    {
        Tipo = TipoDispensacion.VentaAmbulatoria,
        AlmacenId = data.AlmacenId,
        ClienteNombre = cliente,
        Detalles = [new DispensacionDetalleRequest { ProductoId = data.ProductoId, Cantidad = cantidad, PrecioUnitario = 10m }]
    };

    [Fact]
    public async Task El_listado_filtra_por_estado_y_busca_por_numero_o_cliente()
    {
        var data = await CrearStockAsync();
        var a = await Dispensaciones.CrearAsync(Request(data, 1m, "María Quispe"));
        var b = await Dispensaciones.CrearAsync(Request(data, 2m, "Juan Pérez"));
        await Dispensaciones.RegistrarCobroAsync(b.Id, new RegistrarCobroDispensacionRequest { MetodoPago = "Efectivo" });

        var todas = await Consultas.ListarAsync(Pagina);
        var pagadas = await Consultas.ListarAsync(Pagina, estado: EstadoDispensacion.Pagado);
        var porCliente = await Consultas.ListarAsync(Pagina, search: "quispe");
        var porNumero = await Consultas.ListarAsync(Pagina, search: b.Numero);

        Assert.Equal(2, todas.TotalItems);
        Assert.True(todas.Items.First().Id > todas.Items.Last().Id);
        Assert.Equal(b.Id, Assert.Single(pagadas.Items).Id);
        Assert.Equal(a.Id, Assert.Single(porCliente.Items).Id);
        Assert.Equal(b.Id, Assert.Single(porNumero.Items).Id);
    }

    [Fact]
    public async Task Un_usuario_no_administrador_solo_ve_lo_que_creo()
    {
        var data = await CrearStockAsync();
        await Dispensaciones.CrearAsync(Request(data, 1m));

        _app.User.IsAdministrador = false;
        Assert.Equal(1, (await Consultas.ListarAsync(Pagina)).TotalItems);
        Assert.Equal(1, (await Consultas.ObtenerMetricasAsync()).TotalDispensaciones);

        _app.User.UserName = "otro";
        Assert.Equal(0, (await Consultas.ListarAsync(Pagina)).TotalItems);
        Assert.Equal(0, (await Consultas.ObtenerMetricasAsync()).TotalDispensaciones);

        _app.User.UserName = null;
        Assert.Equal(0, (await Consultas.ListarAsync(Pagina)).TotalItems);
    }

    [Fact]
    public async Task El_detalle_incluye_los_items_y_una_dispensacion_inexistente_no_se_encuentra()
    {
        var data = await CrearStockAsync();
        var creada = await Dispensaciones.CrearAsync(Request(data, 3m));

        var detalle = await Consultas.ObtenerPorIdAsync(creada.Id);

        Assert.Equal(creada.Numero, detalle.Numero);
        Assert.Equal(30m, detalle.Total);
        Assert.Equal(3m, Assert.Single(detalle.Detalles).Cantidad);
        await Assert.ThrowsAsync<NotFoundException>(() => Consultas.ObtenerPorIdAsync(9999));
    }

    [Fact]
    public async Task Las_metricas_separan_pendientes_pagadas_y_montos()
    {
        var data = await CrearStockAsync();
        await Dispensaciones.CrearAsync(Request(data, 1m));
        var pagada = await Dispensaciones.CrearAsync(Request(data, 2m));
        await Dispensaciones.RegistrarCobroAsync(pagada.Id, new RegistrarCobroDispensacionRequest { MetodoPago = "Efectivo" });

        var m = await Consultas.ObtenerMetricasAsync();

        Assert.Equal(2, m.TotalDispensaciones);
        Assert.Equal(1, m.TotalPendientesPago);
        Assert.Equal(1, m.TotalPagadas);
        Assert.Equal(20m, m.MontoTotalRecaudado);
        Assert.Equal(10m, m.MontoTotalPendiente);
    }

    [Fact]
    public async Task El_stock_disponible_descuenta_lo_reservado()
    {
        var data = await CrearStockAsync(10m);
        await Dispensaciones.CrearAsync(Request(data, 4m));

        var stock = await Consultas.ListarMedicamentosStockAsync(data.AlmacenId);

        var producto = Assert.Single(stock);
        Assert.Equal(10m, producto.StockFisico);
        Assert.Equal(4m, producto.StockReservado);
        Assert.Equal(6m, producto.StockDisponible);
        Assert.Empty(await Consultas.ListarMedicamentosStockAsync(data.AlmacenId + 100));
    }
}
