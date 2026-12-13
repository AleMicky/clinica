using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Services;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Dtos;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Services;
using Clinica.Api.Modules.Recepcion.Admision.Enums;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.AtencionClinica;

/// <summary>Servicios e insumos de una emergencia, detalle de la cuenta y su facturación al dar el alta.</summary>
public sealed class EmergenciaCuentaTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private IEmergenciaService Emergencias => _app.Get<IEmergenciaService>();
    private IEmergenciaServicioService Servicios => _app.Get<IEmergenciaServicioService>();
    private IEmergenciaInsumoService Insumos => _app.Get<IEmergenciaInsumoService>();
    private IEmergenciaCuentaService Cuenta => _app.Get<IEmergenciaCuentaService>();

    private async Task<(int EmergenciaId, EscenarioClinica Clinica, InventarioData Inventario)> EscenarioAsync()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var data = await InventarioData.CrearAsync(_app.Db);

        var producto = await _app.Db.Productos.SingleAsync(x => x.Id == data.ProductoId);
        producto.PrecioVenta = 10m;
        await _app.Db.SaveChangesAsync();

        var movimientos = _app.Get<IMovimientoInventarioService>();
        var entrada = await movimientos.CrearAsync(new CreateMovimientoInventarioRequest
        {
            TipoMovimientoInventarioId = data.TipoEntradaId,
            AlmacenId = data.AlmacenId,
            FechaMovimiento = DateTime.UtcNow,
            Detalles = [new MovimientoInventarioDetalleRequest { ProductoId = data.ProductoId, Cantidad = 10, CostoUnitario = 5m }]
        });
        await movimientos.ConfirmarAsync(entrada.Id);

        // Sin admisión: la cuenta se abre sola al registrar el primer cargo.
        var emergencia = await Emergencias.RegistrarAsync(new RegistrarEmergenciaRequest
        {
            PacienteId = e.PacienteId,
            MotivoConsulta = "Fractura de antebrazo"
        });
        await Emergencias.IniciarAtencionAsync(emergencia.Id);
        return (emergencia.Id, e, data);
    }

    private static RegistrarEmergenciaServiciosLoteRequest Servicio(EscenarioClinica e, decimal cantidad = 1, decimal precio = 100m) =>
        new() { Servicios = [new RegistrarEmergenciaServicioRequest { ServicioId = e.ServicioId, Cantidad = cantidad, PrecioUnitario = precio }] };

    private static RegistrarEmergenciaInsumoRequest Insumo(InventarioData d, decimal cantidad) =>
        new() { AlmacenId = d.AlmacenId, ProductoId = d.ProductoId, Cantidad = cantidad };

    private static CerrarEmergenciaRequest Alta(EstadoEmergencia estado = EstadoEmergencia.Alta) =>
        new() { Estado = estado, Conducta = "Alta con indicaciones" };

    [Fact]
    public async Task Registrar_un_servicio_abre_la_cuenta_y_lo_suma_a_la_admision()
    {
        var (id, e, _) = await EscenarioAsync();

        var servicios = await Servicios.RegistrarLoteAsync(id, Servicio(e, cantidad: 2, precio: 50m));

        Assert.Single(servicios);
        Assert.Equal(100m, servicios[0].Total);
        var emergencia = await Emergencias.ObtenerAsync(id);
        Assert.NotNull(emergencia.AdmisionId);
        var admision = await _app.Db.Admisiones.AsNoTracking().SingleAsync(a => a.Id == emergencia.AdmisionId);
        Assert.Equal(EstadoAdmision.Confirmada, admision.Estado);
        Assert.Equal(100m, (await _app.Db.AdmisionesDetalles.Where(d => d.AdmisionId == admision.Id && d.Activo).ToListAsync()).Sum(d => d.Total));
    }

    [Fact]
    public async Task No_se_repite_un_servicio_en_la_misma_cuenta()
    {
        var (id, e, _) = await EscenarioAsync();
        await Servicios.RegistrarLoteAsync(id, Servicio(e));

        await Assert.ThrowsAsync<ConflictException>(() => Servicios.RegistrarLoteAsync(id, Servicio(e)));
    }

    [Fact]
    public async Task La_cuenta_detalla_servicios_e_insumos_con_su_total()
    {
        var (id, e, data) = await EscenarioAsync();
        await Servicios.RegistrarLoteAsync(id, Servicio(e, precio: 120m));
        await Insumos.RegistrarAsync(id, Insumo(data, 3));

        var cuenta = await Cuenta.ObtenerAsync(id);

        Assert.Equal(2, cuenta.Lineas.Count);
        Assert.Equal(120m, cuenta.TotalServicios);
        Assert.Equal(30m, cuenta.TotalInsumos);
        Assert.Equal(150m, cuenta.Total);
        Assert.Null(cuenta.VentaId);
    }

    [Fact]
    public async Task Anular_un_servicio_lo_saca_de_la_cuenta()
    {
        var (id, e, _) = await EscenarioAsync();
        var servicio = (await Servicios.RegistrarLoteAsync(id, Servicio(e)))[0];

        await Servicios.AnularAsync(id, servicio.Id, new AnularEmergenciaServicioRequest { MotivoAnulacion = "Error" });

        var cuenta = await Cuenta.ObtenerAsync(id);
        Assert.Empty(cuenta.Lineas);
        Assert.Equal(0m, cuenta.Total);
    }

    [Fact]
    public async Task Al_dar_el_alta_la_cuenta_se_envia_a_caja_como_una_venta()
    {
        var (id, e, data) = await EscenarioAsync();
        await Servicios.RegistrarLoteAsync(id, Servicio(e, precio: 120m));
        await Insumos.RegistrarAsync(id, Insumo(data, 3));

        await Emergencias.CerrarAsync(id, Alta());

        var cuenta = await Cuenta.ObtenerAsync(id);
        Assert.Equal(EstadoAdmision.EnviadaVenta, cuenta.AdmisionEstado);
        Assert.NotNull(cuenta.VentaId);
        Assert.Equal(EstadoVenta.Pendiente, cuenta.VentaEstado);
        var venta = await _app.Db.Ventas.AsNoTracking().SingleAsync(v => v.Id == cuenta.VentaId);
        Assert.Equal(150m, venta.Total);
    }

    [Fact]
    public async Task Sin_cargos_el_alta_no_genera_venta()
    {
        var (id, _, _) = await EscenarioAsync();

        await Emergencias.CerrarAsync(id, Alta());

        Assert.Null((await Cuenta.ObtenerAsync(id)).VentaId);
        Assert.Empty(_app.Db.Ventas);
    }

    private async Task<int> NuevaCamaAsync(string codigo) =>
        (await _app.Get<IInternacionService>().CrearCamaAsync(
            new CamaRequest { Codigo = codigo, Ubicacion = "P1", Estado = EstadoCama.Disponible })).Id;

    [Fact]
    public async Task Al_internar_la_cuenta_sigue_abierta_y_la_internacion_la_hereda()
    {
        var (id, e, _) = await EscenarioAsync();
        await Servicios.RegistrarLoteAsync(id, Servicio(e, precio: 200m));
        var admisionId = (await Emergencias.ObtenerAsync(id)).AdmisionId;
        var cama = await NuevaCamaAsync("C-1");

        var cerrada = await Emergencias.CerrarAsync(id, new CerrarEmergenciaRequest
        {
            Estado = EstadoEmergencia.Internado, Conducta = "Internación", CamaId = cama
        });

        var cuenta = await Cuenta.ObtenerAsync(id);
        Assert.Equal(EstadoAdmision.Confirmada, cuenta.AdmisionEstado);
        Assert.Null(cuenta.VentaId);
        Assert.Equal(cerrada.InternacionNumero, cuenta.InternacionNumero);
        Assert.True(cuenta.InternacionActiva);
        Assert.Equal(admisionId, (await _app.Get<IInternacionService>().ObtenerAsync(cerrada.InternacionId!.Value)).AdmisionId);
    }

    [Fact]
    public async Task Internar_sin_cargos_previos_abre_la_cuenta_para_la_internacion()
    {
        var (id, _, _) = await EscenarioAsync();
        var cama = await NuevaCamaAsync("C-2");

        var cerrada = await Emergencias.CerrarAsync(id, new CerrarEmergenciaRequest
        {
            Estado = EstadoEmergencia.Internado, Conducta = "Internación", CamaId = cama
        });

        var internacion = await _app.Get<IInternacionService>().ObtenerAsync(cerrada.InternacionId!.Value);
        Assert.NotNull(internacion.AdmisionId);
        Assert.Equal((await Emergencias.ObtenerAsync(id)).AdmisionId, internacion.AdmisionId);
    }

    [Fact]
    public async Task El_alta_de_la_internacion_envia_a_caja_toda_la_cuenta_acumulada()
    {
        var (id, e, data) = await EscenarioAsync();
        await Servicios.RegistrarLoteAsync(id, Servicio(e, precio: 200m));
        await Insumos.RegistrarAsync(id, Insumo(data, 2));
        var cama = await NuevaCamaAsync("C-3");
        var cerrada = await Emergencias.CerrarAsync(id, new CerrarEmergenciaRequest
        {
            Estado = EstadoEmergencia.Internado, Conducta = "Internación", CamaId = cama
        });

        await _app.Get<IInternacionService>().DarAltaAsync(
            cerrada.InternacionId!.Value, new AltaInternacionRequest { MotivoAlta = "Mejoría" });

        var cuenta = await Cuenta.ObtenerAsync(id);
        Assert.Equal(EstadoAdmision.EnviadaVenta, cuenta.AdmisionEstado);
        Assert.False(cuenta.InternacionActiva);
        var venta = await _app.Db.Ventas.AsNoTracking().SingleAsync(v => v.Id == cuenta.VentaId);
        Assert.Equal(220m, venta.Total);
    }

    [Fact]
    public async Task El_alta_de_una_internacion_que_no_viene_de_emergencia_no_genera_venta()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var cama = await NuevaCamaAsync("C-4");
        var internaciones = _app.Get<IInternacionService>();
        var internacion = await internaciones.IngresarAsync(new IngresarInternacionRequest
        {
            AdmisionId = e.AdmisionId, CamaId = cama, MotivoIngreso = "Observación"
        });

        await internaciones.DarAltaAsync(internacion.Id, new AltaInternacionRequest { MotivoAlta = "Mejoría" });

        Assert.Empty(_app.Db.Ventas);
    }

    [Fact]
    public async Task Durante_la_internacion_se_siguen_registrando_servicios_e_insumos_en_la_misma_cuenta()
    {
        var (id, e, data) = await EscenarioAsync();
        await Servicios.RegistrarLoteAsync(id, Servicio(e, precio: 200m));
        var cama = await NuevaCamaAsync("C-5");
        var cerrada = await Emergencias.CerrarAsync(id, new CerrarEmergenciaRequest
        {
            Estado = EstadoEmergencia.Internado, Conducta = "Internación", CamaId = cama
        });

        await Insumos.RegistrarAsync(id, Insumo(data, 2));
        var existente = await _app.Db.Servicio.AsNoTracking().SingleAsync(x => x.Id == e.ServicioId);
        var curacion = new Clinica.Api.Modules.Servicios.Servicios.Entity.Servicio
            { Codigo = "CUR-01", Nombre = "Curación", CategoriaServicioId = existente.CategoriaServicioId };
        _app.Db.Add(curacion);
        await _app.Db.SaveChangesAsync();
        await Servicios.RegistrarLoteAsync(id, new RegistrarEmergenciaServiciosLoteRequest
        {
            Servicios = [new RegistrarEmergenciaServicioRequest { ServicioId = curacion.Id, PrecioUnitario = 50m }]
        });
        Assert.Equal(270m, (await Cuenta.ObtenerAsync(id)).Total);

        await _app.Get<IInternacionService>().DarAltaAsync(
            cerrada.InternacionId!.Value, new AltaInternacionRequest { MotivoAlta = "Mejoría" });

        var venta = await _app.Db.Ventas.AsNoTracking().SingleAsync();
        Assert.Equal(270m, venta.Total);
    }

    [Fact]
    public async Task Dada_el_alta_de_la_internacion_ya_no_se_registran_cargos()
    {
        var (id, e, data) = await EscenarioAsync();
        await Servicios.RegistrarLoteAsync(id, Servicio(e));
        var cama = await NuevaCamaAsync("C-6");
        var cerrada = await Emergencias.CerrarAsync(id, new CerrarEmergenciaRequest
        {
            Estado = EstadoEmergencia.Internado, Conducta = "Internación", CamaId = cama
        });
        await _app.Get<IInternacionService>().DarAltaAsync(
            cerrada.InternacionId!.Value, new AltaInternacionRequest { MotivoAlta = "Mejoría" });

        await Assert.ThrowsAsync<ConflictException>(() => Insumos.RegistrarAsync(id, Insumo(data, 1)));
    }

    [Fact]
    public async Task Enviada_la_cuenta_no_se_pueden_anular_cargos()
    {
        var (id, e, data) = await EscenarioAsync();
        var servicio = (await Servicios.RegistrarLoteAsync(id, Servicio(e)))[0];
        var insumo = await Insumos.RegistrarAsync(id, Insumo(data, 1));
        await Emergencias.CerrarAsync(id, Alta());

        await Assert.ThrowsAsync<ConflictException>(() => Servicios.AnularAsync(id, servicio.Id,
            new AnularEmergenciaServicioRequest { MotivoAnulacion = "Tarde" }));
        await Assert.ThrowsAsync<ConflictException>(() => Insumos.AnularAsync(id, insumo.Id,
            new AnularEmergenciaInsumoRequest { MotivoAnulacion = "Tarde" }));
    }
}
