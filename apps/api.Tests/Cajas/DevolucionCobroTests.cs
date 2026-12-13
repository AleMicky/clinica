using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Services;
using Clinica.Api.Modules.Cajas.Cobro.Dtos;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.Cobro.Services;
using Clinica.Api.Modules.Cajas.DevolucionCobro.Dtos;
using Clinica.Api.Modules.Cajas.DevolucionCobro.Services;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Dtos;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Services;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Cajas.TurnoCaja.Services;
using Clinica.Api.Modules.Ventas.Venta.Dtos;
using Clinica.Api.Modules.Ventas.Venta.Entity;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Modules.Ventas.Venta.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Cajas;

public sealed class DevolucionCobroTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private IDevolucionCobroService Devoluciones => _app.Get<IDevolucionCobroService>();
    private IArqueoCajaService Arqueos => _app.Get<IArqueoCajaService>();

    private sealed record CobroCreado(int CobroId, int VentaPagadorId, int VentaId);

    /// <summary>Vende y deja el cobro en estado Registrado (sin confirmar).</summary>
    private async Task<CobroCreado> GenerarCobroAsync(EscenarioClinica e, decimal total)
    {
        var venta = await _app.Get<IVentaService>().CrearAsync(new CreateVentaRequest
        {
            AdmisionId = e.AdmisionId,
            PacienteId = e.PacienteId,
            VendedorId = e.EmpleadoId,
            MonedaId = e.MonedaId,
            Fecha = DateTime.UtcNow,
            Detalles = [new VentaDetalleRequest { ServicioId = e.ServicioId, Cantidad = 1m, PrecioUnitario = total }],
            Pagadores = [new VentaPagadorRequest { Tipo = TipoPagador.Paciente, Monto = total }]
        });

        var pagadorId = venta.Pagadores.Single().Id;
        var cobro = await _app.Get<ICobroService>().GenerarDesdeVentaAsync(
            new GenerarCobroDesdeVentaRequest { VentaPagadorId = pagadorId, CajaId = e.CajaId });

        return new CobroCreado(cobro.Id, pagadorId, venta.Id);
    }

    /// <summary>Vende y cobra por completo en efectivo.</summary>
    private async Task<CobroCreado> CobrarAsync(EscenarioClinica e, decimal total)
    {
        var creado = await GenerarCobroAsync(e, total);

        await _app.Get<ICobroService>().ConfirmarAsync(creado.CobroId, new ConfirmarCobroRequest
        {
            Detalles = [new CobroDetalleRequest { MetodoPagoId = e.EfectivoId, MonedaId = e.MonedaId, Monto = total }]
        });

        return creado;
    }

    private Task<DevolucionCobroResponse> DevolverAsync(
        EscenarioClinica e, int cobroId, decimal monto, int? metodoPagoId = null) =>
        Devoluciones.CrearAsync(new CreateDevolucionCobroRequest
        {
            CobroId = cobroId,
            MetodoPagoId = metodoPagoId ?? e.EfectivoId,
            MonedaId = e.MonedaId,
            Monto = monto,
            Motivo = "Servicio no prestado"
        });

    private async Task<(EstadoCobro Cobro, EstadoVentaPagador Pagador, EstadoVenta Venta)> EstadosAsync(CobroCreado c)
    {
        var cobro = await _app.Db.Cobros.AsNoTracking().SingleAsync(x => x.Id == c.CobroId);
        var pagador = await _app.Db.Set<VentaPagador>().AsNoTracking().SingleAsync(x => x.Id == c.VentaPagadorId);
        var venta = await _app.Db.Ventas.AsNoTracking().SingleAsync(x => x.Id == c.VentaId);
        return (cobro.Estado, pagador.Estado, venta.Estado);
    }

    // =====================================================
    // Crear
    // =====================================================

    [Fact]
    public async Task Una_devolucion_parcial_deja_el_cobro_la_venta_y_el_movimiento_coherentes()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var c = await CobrarAsync(e, 100m);

        var dev = await DevolverAsync(e, c.CobroId, 30m);

        Assert.StartsWith("DEV", dev.Numero);
        Assert.Equal(e.TurnoId, dev.TurnoCaja!.Id);
        Assert.Equal(30m, dev.MontoMonedaBase);

        var (cobro, pagador, venta) = await EstadosAsync(c);
        Assert.Equal(EstadoCobro.DevueltoParcial, cobro);
        Assert.Equal(EstadoVentaPagador.ParcialmentePagado, pagador);
        Assert.Equal(EstadoVenta.ParcialmentePagada, venta);

        var salida = await _app.Db.MovimientosCaja.SingleAsync(m => m.Referencia == dev.Numero);
        Assert.Equal("SALIDA", salida.NaturalezaAplicada);
        Assert.Equal(30m, salida.MontoMonedaBase);
        Assert.True(salida.EsAutomatico);
        Assert.Equal(e.TurnoId, salida.TurnoCajaId);
    }

    [Fact]
    public async Task Devolver_todo_deja_el_cobro_devuelto_y_la_venta_otra_vez_pendiente_de_cobro()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var c = await CobrarAsync(e, 100m);

        await DevolverAsync(e, c.CobroId, 40m);
        await DevolverAsync(e, c.CobroId, 60m);

        var (cobro, pagador, venta) = await EstadosAsync(c);
        Assert.Equal(EstadoCobro.Devuelto, cobro);
        Assert.Equal(EstadoVentaPagador.Pendiente, pagador);
        Assert.Equal(EstadoVenta.PendienteCobro, venta);
    }

    [Fact]
    public async Task No_se_devuelve_mas_de_lo_cobrado()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var c = await CobrarAsync(e, 100m);

        await DevolverAsync(e, c.CobroId, 60m);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => DevolverAsync(e, c.CobroId, 50m));
        Assert.Contains("40", ex.Message);
    }

    [Fact]
    public async Task Solo_se_devuelve_un_cobro_confirmado()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var c = await GenerarCobroAsync(e, 100m);

        await Assert.ThrowsAsync<ConflictException>(() => DevolverAsync(e, c.CobroId, 10m));
    }

    [Fact]
    public async Task Solo_se_devuelve_por_el_metodo_de_pago_con_que_se_cobro()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var c = await CobrarAsync(e, 100m);

        await Assert.ThrowsAsync<ConflictException>(() => DevolverAsync(e, c.CobroId, 10m, e.TarjetaId));
    }

    [Fact]
    public async Task Sin_turno_abierto_del_usuario_no_se_puede_devolver()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var c = await CobrarAsync(e, 100m);
        _app.User.UserId = 9999;

        await Assert.ThrowsAsync<ConflictException>(() => DevolverAsync(e, c.CobroId, 10m));
    }

    [Fact]
    public async Task Un_cobro_devuelto_ya_no_se_puede_anular()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var c = await CobrarAsync(e, 100m);
        await DevolverAsync(e, c.CobroId, 10m);

        await Assert.ThrowsAsync<ConflictException>(() =>
            _app.Get<ICobroService>().AnularAsync(c.CobroId, new AnularCobroRequest { MotivoAnulacion = "error" }));
    }

    /// <summary>Cierra el turno por fuera del flujo normal y abre otro de la misma cajera con ese fondo.</summary>
    private async Task AbrirTurnoNuevoAsync(EscenarioClinica e, decimal montoInicial)
    {
        var viejo = await _app.Db.TurnosCaja.SingleAsync(t => t.Id == e.TurnoId!.Value);
        viejo.Estado = EstadoTurnoCaja.Cerrado;
        viejo.FechaHoraCierre = DateTime.UtcNow;
        _app.Db.TurnosCaja.Add(new TurnoCaja
        {
            CajaId = e.CajaId,
            EmpleadoId = e.EmpleadoId,
            FechaHoraApertura = DateTime.UtcNow,
            MontoInicial = montoInicial,
            Estado = EstadoTurnoCaja.Abierto
        });
        await _app.Db.SaveChangesAsync();
    }

    [Fact]
    public async Task Una_devolucion_en_efectivo_no_puede_superar_el_efectivo_del_turno_que_devuelve()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var c = await CobrarAsync(e, 500m);
        await AbrirTurnoNuevoAsync(e, montoInicial: 0m);

        var error = await Assert.ThrowsAsync<ConflictException>(() => DevolverAsync(e, c.CobroId, 500m));
        Assert.Contains("efectivo disponible", error.Message);
    }

    [Fact]
    public async Task Con_fondo_suficiente_en_el_turno_nuevo_se_devuelve_un_cobro_de_un_turno_cerrado()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var c = await CobrarAsync(e, 500m);
        await AbrirTurnoNuevoAsync(e, montoInicial: 600m);

        var dev = await DevolverAsync(e, c.CobroId, 500m);

        Assert.Equal(500m, dev.Monto);
        Assert.NotEqual(e.TurnoId, dev.TurnoCaja!.Id);
    }

    [Fact]
    public async Task Una_devolucion_por_un_metodo_que_no_es_efectivo_no_depende_del_efectivo_de_la_caja()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var creado = await GenerarCobroAsync(e, 200m);
        await _app.Get<ICobroService>().ConfirmarAsync(creado.CobroId, new ConfirmarCobroRequest
        {
            Detalles = [new CobroDetalleRequest { MetodoPagoId = e.TarjetaId, MonedaId = e.MonedaId, Monto = 200m }]
        });
        await AbrirTurnoNuevoAsync(e, montoInicial: 0m);

        var dev = await DevolverAsync(e, creado.CobroId, 200m, e.TarjetaId);

        Assert.Equal(200m, dev.Monto);
    }

    // =====================================================
    // Anular
    // =====================================================

    [Fact]
    public async Task Anular_una_devolucion_restituye_el_cobro_la_venta_y_el_movimiento()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var c = await CobrarAsync(e, 100m);
        var dev = await DevolverAsync(e, c.CobroId, 100m);

        var anulada = await Devoluciones.AnularAsync(dev.Id, new AnularDevolucionCobroRequest { Motivo = "Error de caja" });

        Assert.False(anulada.Activo);
        Assert.Equal("Error de caja", anulada.MotivoAnulacion);

        var (cobro, pagador, venta) = await EstadosAsync(c);
        Assert.Equal(EstadoCobro.Confirmado, cobro);
        Assert.Equal(EstadoVentaPagador.Pagado, pagador);
        Assert.Equal(EstadoVenta.Pagada, venta);

        var salida = await _app.Db.MovimientosCaja.SingleAsync(m => m.Referencia == dev.Numero);
        Assert.False(salida.Activo);

        await Assert.ThrowsAsync<ConflictException>(() =>
            Devoluciones.AnularAsync(dev.Id, new AnularDevolucionCobroRequest { Motivo = "otra vez" }));
    }

    [Fact]
    public async Task No_se_anula_una_devolucion_de_un_turno_cerrado()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var c = await CobrarAsync(e, 100m);
        var dev = await DevolverAsync(e, c.CobroId, 20m);

        await RegistrarArqueoExactoAsync(e);
        await _app.Get<ITurnoCajaService>().CerrarAsync(e.TurnoId!.Value, new CerrarTurnoCajaRequest());

        await Assert.ThrowsAsync<ConflictException>(() =>
            Devoluciones.AnularAsync(dev.Id, new AnularDevolucionCobroRequest { Motivo = "tarde" }));
    }

    // =====================================================
    // Arqueo
    // =====================================================

    private async Task<ArqueoCajaResponse> RegistrarArqueoExactoAsync(EscenarioClinica e)
    {
        var resumen = await Arqueos.ObtenerResumenAsync(e.TurnoId!.Value);

        return await Arqueos.RegistrarAsync(new RegistrarArqueoCajaRequest
        {
            TurnoCajaId = e.TurnoId.Value,
            Detalles = resumen.Detalles
                .Select(d => new ArqueoCajaDetalleRequest
                {
                    MetodoPagoId = d.MetodoPagoId,
                    MonedaId = d.MonedaId,
                    MontoContado = d.MontoEsperado
                })
                .ToList()
        });
    }

    private async Task<decimal> EsperadoEfectivoAsync(EscenarioClinica e)
    {
        var resumen = await Arqueos.ObtenerResumenAsync(e.TurnoId!.Value);
        return resumen.Detalles.Single(d => d.MetodoPagoId == e.EfectivoId && d.MonedaId == e.MonedaId).MontoEsperado;
    }

    [Fact]
    public async Task El_arqueo_resta_las_devoluciones_y_sigue_contando_el_cobro_devuelto()
    {
        var e = await EscenarioClinica.CrearAsync(_app, montoInicial: 50m);
        var c = await CobrarAsync(e, 100m);
        Assert.Equal(150m, await EsperadoEfectivoAsync(e));

        await DevolverAsync(e, c.CobroId, 30m);
        Assert.Equal(120m, await EsperadoEfectivoAsync(e));

        // Devolver todo: el cobro pasa a Devuelto pero el dinero entró y salió (50 de fondo inicial).
        await DevolverAsync(e, c.CobroId, 70m);
        Assert.Equal(50m, await EsperadoEfectivoAsync(e));
    }

    [Fact]
    public async Task El_arqueo_suma_los_ingresos_y_resta_los_egresos_manuales_sin_duplicar_los_automaticos()
    {
        var e = await EscenarioClinica.CrearAsync(_app, montoInicial: 100m);
        await CobrarAsync(e, 200m);

        var catalogo = _app.Get<IMovimientoCajaCatalogoService>();
        var tipos = await catalogo.ListarTiposAsync();
        var ingreso = tipos.First(t => t.Naturaleza == "ENTRADA");
        var egreso = tipos.First(t => t.Naturaleza == "SALIDA");
        var conceptoIngreso = await catalogo.CrearConceptoAsync(new CreateConceptoMovimientoCajaRequest
        {
            TipoMovimientoCajaId = ingreso.Id, Codigo = "aporte", Nombre = "Aporte"
        });
        var conceptoEgreso = await catalogo.CrearConceptoAsync(new CreateConceptoMovimientoCajaRequest
        {
            TipoMovimientoCajaId = egreso.Id, Codigo = "gasto", Nombre = "Gasto menor"
        });

        var movimientos = _app.Get<IMovimientoCajaService>();
        await movimientos.RegistrarAsync(new RegistrarMovimientoCajaRequest
        {
            TurnoCajaId = e.TurnoId!.Value, TipoMovimientoCajaId = ingreso.Id,
            ConceptoMovimientoCajaId = conceptoIngreso.Id, MonedaId = e.MonedaId, Monto = 20m
        });
        await movimientos.RegistrarAsync(new RegistrarMovimientoCajaRequest
        {
            TurnoCajaId = e.TurnoId!.Value, TipoMovimientoCajaId = egreso.Id,
            ConceptoMovimientoCajaId = conceptoEgreso.Id, MonedaId = e.MonedaId, Monto = 5m
        });

        // 100 inicial + 200 cobro + 20 ingreso manual - 5 egreso manual.
        Assert.Equal(315m, await EsperadoEfectivoAsync(e));
    }

    [Fact]
    public async Task Un_cobro_anulado_en_el_turno_no_altera_el_efectivo_esperado()
    {
        var e = await EscenarioClinica.CrearAsync(_app, montoInicial: 100m);
        var c = await CobrarAsync(e, 80m);

        await _app.Get<ICobroService>().AnularAsync(c.CobroId, new AnularCobroRequest { MotivoAnulacion = "error" });

        // Entrada y reversión son automáticas y el cobro ya no cuenta: solo queda el fondo inicial.
        Assert.Equal(100m, await EsperadoEfectivoAsync(e));
    }
}
