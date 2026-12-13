using Clinica.Api.Modules.Cajas.Cobro.Dtos;
using Clinica.Api.Modules.Cajas.Cobro.Services;
using Clinica.Api.Modules.Cajas.CobroMostrador.Dtos;
using Clinica.Api.Modules.Cajas.CobroMostrador.Services;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Dtos;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Services;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Ventas.Venta.Dtos;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Modules.Ventas.Venta.Services;
using Clinica.Api.Modules.Cajas.Caja.Entity;
using Clinica.Api.Modules.RecursosHumanos.Empleado.Entity;
using Clinica.Api.Modules.Seguridad.Personas.Entity;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Cajas;

/// <summary>Restricciones de quién puede operar la caja y de qué movimientos se pueden deshacer.</summary>
public sealed class EndurecimientoCajaTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private IMovimientoCajaService Movimientos => _app.Get<IMovimientoCajaService>();

    private async Task<int> GenerarCobroAsync(EscenarioClinica e, decimal total)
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

        var cobro = await _app.Get<ICobroService>().GenerarDesdeVentaAsync(
            new GenerarCobroDesdeVentaRequest { VentaPagadorId = venta.Pagadores.Single().Id, CajaId = e.CajaId });

        return cobro.Id;
    }

    private Task ConfirmarAsync(EscenarioClinica e, int cobroId, decimal total) =>
        _app.Get<ICobroService>().ConfirmarAsync(cobroId, new ConfirmarCobroRequest
        {
            Detalles = [new CobroDetalleRequest { MetodoPagoId = e.EfectivoId, MonedaId = e.MonedaId, Monto = total }]
        });

    private async Task<(int IngresoId, int EgresoId)> ConceptosAsync()
    {
        var catalogo = _app.Get<IMovimientoCajaCatalogoService>();
        var tipos = await catalogo.ListarTiposAsync();
        var ingreso = tipos.First(t => t.Naturaleza == "ENTRADA");
        var egreso = tipos.First(t => t.Naturaleza == "SALIDA");

        var cIngreso = await catalogo.CrearConceptoAsync(new CreateConceptoMovimientoCajaRequest
        {
            TipoMovimientoCajaId = ingreso.Id, Codigo = "aporte", Nombre = "Aporte"
        });
        var cEgreso = await catalogo.CrearConceptoAsync(new CreateConceptoMovimientoCajaRequest
        {
            TipoMovimientoCajaId = egreso.Id, Codigo = "gasto", Nombre = "Gasto menor"
        });

        return (cIngreso.Id, cEgreso.Id);
    }

    private async Task<MovimientoCajaResponse> RegistrarAsync(EscenarioClinica e, bool ingreso, decimal monto)
    {
        var tipos = await _app.Get<IMovimientoCajaCatalogoService>().ListarTiposAsync();
        var tipo = tipos.First(t => t.Naturaleza == (ingreso ? "ENTRADA" : "SALIDA"));
        var concepto = (await _app.Get<IMovimientoCajaCatalogoService>().ListarConceptosAsync(tipo.Id)).First();

        return await Movimientos.RegistrarAsync(new RegistrarMovimientoCajaRequest
        {
            TurnoCajaId = e.TurnoId!.Value,
            TipoMovimientoCajaId = tipo.Id,
            ConceptoMovimientoCajaId = concepto.Id,
            MonedaId = e.MonedaId,
            Monto = monto
        });
    }

    // ---------- Confirmar cobros ----------

    [Fact]
    public async Task Un_cajero_no_confirma_cobros_del_turno_de_otro()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var cobroId = await GenerarCobroAsync(e, 100m);

        _app.User.IsAdministradorCaja = false;
        _app.User.UserId = 9999;

        var error = await Assert.ThrowsAsync<ConflictException>(() => ConfirmarAsync(e, cobroId, 100m));
        Assert.Contains("propio turno", error.Message);
    }

    [Fact]
    public async Task El_cajero_dueno_del_turno_y_el_administrador_si_confirman()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var propio = await GenerarCobroAsync(e, 100m);
        _app.User.IsAdministradorCaja = false;

        await ConfirmarAsync(e, propio, 100m);

        var ajeno = await GenerarCobroAsync(e, 50m);
        _app.User.UserId = 9999;
        _app.User.IsAdministradorCaja = true;

        await ConfirmarAsync(e, ajeno, 50m);
    }

    // ---------- Movimientos ----------

    [Fact]
    public async Task Un_movimiento_automatico_no_se_elimina_a_mano()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await ConfirmarAsync(e, await GenerarCobroAsync(e, 100m), 100m);

        var automatico = await _app.Db.MovimientosCaja.AsNoTracking().SingleAsync(m => m.EsAutomatico);

        var error = await Assert.ThrowsAsync<ConflictException>(() => Movimientos.EliminarAsync(automatico.Id));
        Assert.Contains("anule el cobro", error.Message);
    }

    [Fact]
    public async Task Un_egreso_no_puede_superar_el_efectivo_de_la_caja()
    {
        var e = await EscenarioClinica.CrearAsync(_app, montoInicial: 50m);
        await ConceptosAsync();

        await Assert.ThrowsAsync<ConflictException>(() => RegistrarAsync(e, ingreso: false, monto: 60m));

        await RegistrarAsync(e, ingreso: false, monto: 50m);
        await Assert.ThrowsAsync<ConflictException>(() => RegistrarAsync(e, ingreso: false, monto: 0.01m));
    }

    [Fact]
    public async Task Anular_un_ingreso_ya_gastado_dejaria_la_caja_en_negativo()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await ConceptosAsync();

        var ingreso = await RegistrarAsync(e, ingreso: true, monto: 40m);
        await RegistrarAsync(e, ingreso: false, monto: 30m);

        await Assert.ThrowsAsync<ConflictException>(() => Movimientos.EliminarAsync(ingreso.Id));
    }

    // ---------- Cobro de mostrador ----------

    private static OrigenCobroMostrador Origen(string numero, decimal total = 30m) => new()
    {
        Numero = numero,
        Descripcion = "Dispensación",
        Etiqueta = "Farmacia",
        ConceptoIngresoCodigo = "ING-FAR",
        ConceptoIngresoNombre = "Ingreso Farmacia",
        Subtotal = total,
        Total = total
    };

    [Fact]
    public async Task Cobrar_dos_veces_el_mismo_documento_no_duplica_el_ingreso()
    {
        await EscenarioClinica.CrearAsync(_app);
        var mostrador = _app.Get<ICobroMostradorService>();
        var origen = Origen("DIS-000001");

        await mostrador.GenerarCobroPendienteAsync(origen);
        await mostrador.CobrarAsync(origen, "Efectivo", null);
        await mostrador.CobrarAsync(origen, "Efectivo", null);
        await _app.Db.SaveChangesAsync();

        var ingresos = await _app.Db.MovimientosCaja.CountAsync(m => m.NaturalezaAplicada == "ENTRADA");
        Assert.Equal(1, ingresos);
    }

    [Fact]
    public async Task Con_varias_cajas_abiertas_y_sin_turno_propio_no_se_elige_una_al_azar()
    {
        var e = await EscenarioClinica.CrearAsync(_app);

        var persona = new Persona { Nombres = "Luis", ApellidoPaterno = "Segundo", TipoDocumento = "CI", NumeroDocumento = "1111111" };
        _app.Db.Personas.Add(persona);
        await _app.Db.SaveChangesAsync();
        var empleado = new Empleado { PersonaId = persona.Id };
        var caja = new Caja { Codigo = "CAJA-02", Nombre = "Caja secundaria" };
        _app.Db.AddRange(empleado, caja);
        await _app.Db.SaveChangesAsync();
        _app.Db.TurnosCaja.Add(new TurnoCaja
        {
            CajaId = caja.Id, EmpleadoId = empleado.Id, FechaHoraApertura = DateTime.UtcNow, Estado = EstadoTurnoCaja.Abierto
        });
        await _app.Db.SaveChangesAsync();

        // Un usuario sin ficha de empleado (p. ej. Farmacia) no tiene turno propio.
        _app.User.UserId = 9999;

        var numero = await _app.Get<ICobroMostradorService>().GenerarCobroPendienteAsync(Origen("DIS-000002"));

        Assert.Null(numero);
        Assert.NotNull(e.TurnoId);
    }

    [Fact]
    public async Task Con_una_sola_caja_abierta_y_sin_turno_propio_se_usa_esa()
    {
        await EscenarioClinica.CrearAsync(_app);
        _app.User.UserId = 9999;

        var numero = await _app.Get<ICobroMostradorService>().GenerarCobroPendienteAsync(Origen("DIS-000003"));

        Assert.NotNull(numero);
    }
}
