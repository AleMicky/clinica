using Clinica.Api.Data;
using Clinica.Api.Data.Seed;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.Farmacia.Dispensacion.Dtos;
using Clinica.Api.Modules.Farmacia.Dispensacion.Services;
using Clinica.Api.Modules.Parametros.Moneda.Entity;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Maestros;

public sealed class DatosMaestrosTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Una_base_vacia_informa_todos_los_datos_maestros_faltantes()
    {
        var faltantes = await DatosMaestrosCheck.ObtenerFaltantesAsync(_app.Db);

        Assert.Contains("Moneda base", faltantes);
        Assert.Contains("Al menos un método de pago activo", faltantes);
        Assert.Contains(faltantes, x => x.Contains("Servicio de farmacia"));
        Assert.Contains(faltantes, x => x.Contains("Paciente de mostrador"));
        Assert.Contains("Concepto de caja ING-FAR", faltantes);
        Assert.Contains("Tipo de movimiento de inventario DESPACHO_VENTA", faltantes);
    }

    [Fact]
    public async Task Despues_de_sembrar_no_falta_ningun_dato_maestro()
    {
        await MaestrosData.SembrarAsync(_app);

        Assert.Empty(await DatosMaestrosCheck.ObtenerFaltantesAsync(_app.Db));
    }

    [Fact]
    public async Task Sembrar_dos_veces_no_duplica_datos()
    {
        await MaestrosData.SembrarAsync(_app);
        var monedas = await _app.Db.Monedas.CountAsync();
        var metodos = await _app.Db.MetodosPago.CountAsync();
        var servicios = await _app.Db.Servicio.CountAsync();
        var pacientes = await _app.Db.Pacientes.CountAsync();
        var conceptos = await _app.Db.ConceptosMovimientoCaja.CountAsync();

        await MaestrosData.SembrarAsync(_app);

        Assert.Equal(monedas, await _app.Db.Monedas.CountAsync());
        Assert.Equal(metodos, await _app.Db.MetodosPago.CountAsync());
        Assert.Equal(servicios, await _app.Db.Servicio.CountAsync());
        Assert.Equal(pacientes, await _app.Db.Pacientes.CountAsync());
        Assert.Equal(conceptos, await _app.Db.ConceptosMovimientoCaja.CountAsync());
    }

    [Fact]
    public async Task El_seed_de_moneda_convierte_en_base_a_un_BOB_existente_sin_duplicarlo()
    {
        // TarifarioSeed crea BOB con EsBase = false
        _app.Db.Monedas.Add(new Moneda { Codigo = "BOB", Nombre = "BOB", Simbolo = "BOB", EsBase = false });
        await _app.Db.SaveChangesAsync();

        await MonedaSeed.SeedAsync(_app.Services);

        _app.Db.ChangeTracker.Clear();
        var moneda = await _app.Db.Monedas.SingleAsync();
        Assert.True(moneda.EsBase);
    }

    [Fact]
    public async Task Cobrar_una_dispensacion_sin_metodos_de_pago_configurados_informa_que_falta_el_dato()
    {
        // Todo sembrado salvo los métodos de pago, con un turno abierto.
        await MonedaSeed.SeedAsync(_app.Services);
        await TipoMovimientoCajaSeed.SeedAsync(_app.Services);
        await TipoMovimientoInventarioSeed.SeedAsync(_app.Services);
        await FarmaciaMostradorSeed.SeedAsync(_app.Services);
        _app.Db.ChangeTracker.Clear();

        var inventario = await InventarioData.CrearAsync(_app.Db);
        await CajaData.CrearTurnoAbiertoAsync(_app.Db);
        var movimientos = _app.Get<IMovimientoInventarioService>();
        var entrada = await movimientos.CrearAsync(new CreateMovimientoInventarioRequest
        {
            TipoMovimientoInventarioId = inventario.TipoEntradaId,
            AlmacenId = inventario.AlmacenId,
            FechaMovimiento = DateTime.UtcNow,
            Detalles =
            [
                new MovimientoInventarioDetalleRequest
                {
                    ProductoId = inventario.ProductoId, Cantidad = 5m, CostoUnitario = 1m
                }
            ]
        });
        await movimientos.ConfirmarAsync(entrada.Id);

        var dispensaciones = _app.Get<IDispensacionService>();
        var dispensacion = await dispensaciones.CrearAsync(new CreateDispensacionRequest
        {
            AlmacenId = inventario.AlmacenId,
            ClienteNombre = "Cliente",
            Detalles =
            [
                new DispensacionDetalleRequest
                {
                    ProductoId = inventario.ProductoId, Cantidad = 1m, PrecioUnitario = 10m
                }
            ]
        });

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            dispensaciones.RegistrarCobroAsync(
                dispensacion.Id,
                new RegistrarCobroDispensacionRequest { MetodoPago = "Efectivo" }));

        Assert.Contains("método de pago", error.Message);
        Assert.Contains("seeds", error.Message);
    }

    [Fact]
    public async Task Entregar_sin_el_tipo_de_movimiento_configurado_informa_cual_falta()
    {
        await MaestrosData.SembrarAsync(_app);
        var tipo = await _app.Db.TiposMovimientoInventario.SingleAsync(t => t.Codigo == "DESPACHO_VENTA");
        _app.Db.TiposMovimientoInventario.Remove(tipo);
        await _app.Db.SaveChangesAsync();

        var inventario = await InventarioData.CrearAsync(_app.Db);
        var movimientos = _app.Get<IMovimientoInventarioService>();
        var entrada = await movimientos.CrearAsync(new CreateMovimientoInventarioRequest
        {
            TipoMovimientoInventarioId = inventario.TipoEntradaId,
            AlmacenId = inventario.AlmacenId,
            FechaMovimiento = DateTime.UtcNow,
            Detalles =
            [
                new MovimientoInventarioDetalleRequest
                {
                    ProductoId = inventario.ProductoId, Cantidad = 5m, CostoUnitario = 1m
                }
            ]
        });
        await movimientos.ConfirmarAsync(entrada.Id);

        var dispensaciones = _app.Get<IDispensacionService>();
        var dispensacion = await dispensaciones.CrearAsync(new CreateDispensacionRequest
        {
            AlmacenId = inventario.AlmacenId,
            ClienteNombre = "Cliente",
            Detalles =
            [
                new DispensacionDetalleRequest
                {
                    ProductoId = inventario.ProductoId, Cantidad = 1m, PrecioUnitario = 10m
                }
            ]
        });
        await dispensaciones.RegistrarCobroAsync(
            dispensacion.Id,
            new RegistrarCobroDispensacionRequest { MetodoPago = "Efectivo" });

        var error = await Assert.ThrowsAsync<BusinessException>(() =>
            dispensaciones.EntregarMedicamentosAsync(dispensacion.Id));

        Assert.Contains("DESPACHO_VENTA", error.Message);
    }
}
