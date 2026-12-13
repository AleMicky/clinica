using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Services;
using Clinica.Api.Modules.Cajas.Caja.Entity;
using Clinica.Api.Modules.Cajas.Cobro.Dtos;
using Clinica.Api.Modules.Cajas.Cobro.Entity;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.Cobro.Services;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Cajas.TurnoCaja.Services;
using Clinica.Api.Modules.RecursosHumanos.Empleado.Entity;
using Clinica.Api.Modules.Seguridad.Personas.Entity;
using Clinica.Api.Modules.Ventas.Venta.Dtos;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Modules.Ventas.Venta.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Cajas;

public sealed class TurnoYArqueoTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private ITurnoCajaService Turnos => _app.Get<ITurnoCajaService>();
    private IArqueoCajaService Arqueos => _app.Get<IArqueoCajaService>();

    private static AbrirTurnoCajaRequest Apertura(int cajaId, int empleadoId, decimal montoInicial = 0m) => new()
    {
        CajaId = cajaId,
        EmpleadoId = empleadoId,
        MontoInicial = montoInicial
    };

    /// <summary>Crea una venta y la cobra (efectivo o tarjeta) en el turno abierto de la caja.</summary>
    private async Task CobrarVentaAsync(EscenarioClinica e, decimal total, int? metodoPagoId = null)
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

        await _app.Get<ICobroService>().ConfirmarAsync(cobro.Id, new ConfirmarCobroRequest
        {
            Detalles =
            [
                new CobroDetalleRequest
                {
                    MetodoPagoId = metodoPagoId ?? e.EfectivoId,
                    MonedaId = e.MonedaId,
                    Monto = total
                }
            ]
        });
    }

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

    // =====================================================
    // Apertura de turnos
    // =====================================================

    [Fact]
    public async Task Abrir_un_turno_lo_deja_abierto_con_su_monto_inicial()
    {
        var e = await EscenarioClinica.CrearAsync(_app, conTurnoAbierto: false);

        var turno = await Turnos.AbrirAsync(Apertura(e.CajaId, e.EmpleadoId, 150m));

        Assert.Equal(EstadoTurnoCaja.Abierto, turno.Estado);
        Assert.Equal(150m, turno.MontoInicial);
        Assert.Null(turno.FechaHoraCierre);
    }

    [Fact]
    public async Task El_monto_inicial_no_puede_ser_negativo()
    {
        var e = await EscenarioClinica.CrearAsync(_app, conTurnoAbierto: false);

        await Assert.ThrowsAsync<BusinessException>(() =>
            Turnos.AbrirAsync(Apertura(e.CajaId, e.EmpleadoId, -1m)));
    }

    [Fact]
    public async Task Una_caja_no_puede_tener_dos_turnos_abiertos()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var otro = await CrearEmpleadoAsync("Luis", "Segundo", "1111111");

        await Assert.ThrowsAsync<ConflictException>(() => Turnos.AbrirAsync(Apertura(e.CajaId, otro)));
    }

    [Fact]
    public async Task Un_cajero_no_puede_tener_dos_turnos_abiertos_en_cajas_distintas()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var otraCaja = new Caja { Codigo = "CAJA-02", Nombre = "Caja secundaria" };
        _app.Db.Cajas.Add(otraCaja);
        await _app.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<ConflictException>(() => Turnos.AbrirAsync(Apertura(otraCaja.Id, e.EmpleadoId)));
    }

    [Fact]
    public async Task No_se_abre_turno_en_una_caja_o_con_un_empleado_inexistentes()
    {
        var e = await EscenarioClinica.CrearAsync(_app, conTurnoAbierto: false);

        await Assert.ThrowsAsync<NotFoundException>(() => Turnos.AbrirAsync(Apertura(9999, e.EmpleadoId)));
        await Assert.ThrowsAsync<NotFoundException>(() => Turnos.AbrirAsync(Apertura(e.CajaId, 9999)));
    }

    [Fact]
    public async Task Un_turno_cerrado_libera_la_caja_para_un_turno_nuevo()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await RegistrarArqueoExactoAsync(e);
        await Turnos.CerrarAsync(e.TurnoId!.Value, new CerrarTurnoCajaRequest());

        var nuevo = await Turnos.AbrirAsync(Apertura(e.CajaId, e.EmpleadoId));

        Assert.Equal(EstadoTurnoCaja.Abierto, nuevo.Estado);
        Assert.NotEqual(e.TurnoId, nuevo.Id);
    }

    // =====================================================
    // Arqueo
    // =====================================================

    [Fact]
    public async Task El_resumen_del_arqueo_suma_el_monto_inicial_y_solo_los_cobros_confirmados()
    {
        var e = await EscenarioClinica.CrearAsync(_app, montoInicial: 50m);
        await CobrarVentaAsync(e, 100m);
        await CobrarVentaAsync(e, 30m, e.TarjetaId);

        var resumen = await Arqueos.ObtenerResumenAsync(e.TurnoId!.Value);

        var efectivo = resumen.Detalles.Single(d => d.MetodoPagoId == e.EfectivoId);
        var tarjeta = resumen.Detalles.Single(d => d.MetodoPagoId == e.TarjetaId);
        Assert.Equal(150m, efectivo.MontoEsperado); // 50 inicial + 100 cobrado
        Assert.Equal(30m, tarjeta.MontoEsperado);
        Assert.Equal(180m, resumen.TotalEsperado);
    }

    [Fact]
    public async Task Un_cobro_registrado_sin_confirmar_no_cuenta_en_el_arqueo()
    {
        var e = await EscenarioClinica.CrearAsync(_app, montoInicial: 20m);
        var venta = await _app.Get<IVentaService>().CrearAsync(new CreateVentaRequest
        {
            AdmisionId = e.AdmisionId,
            PacienteId = e.PacienteId,
            VendedorId = e.EmpleadoId,
            MonedaId = e.MonedaId,
            Fecha = DateTime.UtcNow,
            Detalles = [new VentaDetalleRequest { ServicioId = e.ServicioId, Cantidad = 1m, PrecioUnitario = 80m }],
            Pagadores = [new VentaPagadorRequest { Tipo = TipoPagador.Paciente, Monto = 80m }]
        });
        await _app.Get<ICobroService>().GenerarDesdeVentaAsync(new GenerarCobroDesdeVentaRequest
        {
            VentaPagadorId = venta.Pagadores.Single().Id,
            CajaId = e.CajaId
        });

        var resumen = await Arqueos.ObtenerResumenAsync(e.TurnoId!.Value);

        Assert.Equal(20m, resumen.TotalEsperado);
    }

    [Fact]
    public async Task Un_cobro_anulado_deja_de_contar_en_el_arqueo()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await CobrarVentaAsync(e, 100m);
        var cobro = await _app.Db.Cobros.AsNoTracking().SingleAsync();

        await _app.Get<ICobroService>().AnularAsync(cobro.Id, new AnularCobroRequest { MotivoAnulacion = "Error de caja" });

        var resumen = await Arqueos.ObtenerResumenAsync(e.TurnoId!.Value);
        Assert.Equal(0m, resumen.TotalEsperado);
    }

    [Fact]
    public async Task Un_arqueo_exacto_no_tiene_diferencia()
    {
        var e = await EscenarioClinica.CrearAsync(_app, montoInicial: 10m);
        await CobrarVentaAsync(e, 90m);

        var arqueo = await RegistrarArqueoExactoAsync(e);

        Assert.Equal(100m, arqueo.TotalEsperado);
        Assert.Equal(100m, arqueo.TotalContado);
        Assert.Equal(0m, arqueo.Diferencia);
    }

    [Fact]
    public async Task Un_faltante_o_sobrante_se_registra_como_diferencia_con_signo()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await CobrarVentaAsync(e, 100m);

        var faltante = await Arqueos.RegistrarAsync(new RegistrarArqueoCajaRequest
        {
            TurnoCajaId = e.TurnoId!.Value,
            Detalles = [new ArqueoCajaDetalleRequest { MetodoPagoId = e.EfectivoId, MonedaId = e.MonedaId, MontoContado = 95m }]
        });

        Assert.Equal(100m, faltante.TotalEsperado);
        Assert.Equal(95m, faltante.TotalContado);
        Assert.Equal(-5m, faltante.Diferencia);
        Assert.Equal(-5m, Assert.Single(faltante.Detalles).Diferencia);
    }

    [Fact]
    public async Task El_arqueo_debe_contar_todos_los_metodos_de_pago_del_turno()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await CobrarVentaAsync(e, 100m);
        await CobrarVentaAsync(e, 40m, e.TarjetaId);

        var error = await Assert.ThrowsAsync<ConflictException>(() => Arqueos.RegistrarAsync(new RegistrarArqueoCajaRequest
        {
            TurnoCajaId = e.TurnoId!.Value,
            Detalles = [new ArqueoCajaDetalleRequest { MetodoPagoId = e.EfectivoId, MonedaId = e.MonedaId, MontoContado = 100m }]
        }));

        Assert.Contains("todos los métodos de pago", error.Message);
    }

    [Fact]
    public async Task El_arqueo_no_acepta_metodos_que_no_corresponden_al_turno()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await CobrarVentaAsync(e, 100m);
        var detalles = (await Arqueos.ObtenerResumenAsync(e.TurnoId!.Value)).Detalles
            .Select(d => new ArqueoCajaDetalleRequest { MetodoPagoId = d.MetodoPagoId, MonedaId = d.MonedaId, MontoContado = d.MontoEsperado })
            .Append(new ArqueoCajaDetalleRequest { MetodoPagoId = e.TarjetaId, MonedaId = e.MonedaId, MontoContado = 10m })
            .ToList();

        await Assert.ThrowsAsync<ConflictException>(() => Arqueos.RegistrarAsync(new RegistrarArqueoCajaRequest
        {
            TurnoCajaId = e.TurnoId!.Value,
            Detalles = detalles
        }));
    }

    [Fact]
    public async Task Un_nuevo_arqueo_reemplaza_al_vigente_y_requiere_detalles()
    {
        var e = await EscenarioClinica.CrearAsync(_app);

        await Assert.ThrowsAsync<ConflictException>(() => Arqueos.RegistrarAsync(new RegistrarArqueoCajaRequest
        {
            TurnoCajaId = e.TurnoId!.Value,
            Detalles = []
        }));

        var primero = await RegistrarArqueoExactoAsync(e);
        var segundo = await RegistrarArqueoExactoAsync(e);

        var vigentes = await _app.Db.ArqueosCaja
            .Where(a => a.TurnoCajaId == e.TurnoId!.Value && a.Activo)
            .Select(a => a.Id)
            .ToListAsync();

        Assert.Equal([segundo.Id], vigentes);
        Assert.NotEqual(primero.Id, segundo.Id);
    }

    [Fact]
    public async Task No_se_hace_arqueo_de_un_turno_cerrado()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await RegistrarArqueoExactoAsync(e);
        await Turnos.CerrarAsync(e.TurnoId!.Value, new CerrarTurnoCajaRequest());

        await Assert.ThrowsAsync<ConflictException>(() => Arqueos.ObtenerResumenAsync(e.TurnoId!.Value));
    }

    // =====================================================
    // Cierre de turno
    // =====================================================

    [Fact]
    public async Task No_se_cierra_un_turno_sin_arqueo()
    {
        var e = await EscenarioClinica.CrearAsync(_app);

        var error = await Assert.ThrowsAsync<ConflictException>(() =>
            Turnos.CerrarAsync(e.TurnoId!.Value, new CerrarTurnoCajaRequest()));

        Assert.Contains("arqueo", error.Message);
    }

    [Fact]
    public async Task Con_arqueo_el_turno_se_cierra_y_queda_registrado_el_cierre()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await CobrarVentaAsync(e, 100m);
        await RegistrarArqueoExactoAsync(e);

        var cerrado = await Turnos.CerrarAsync(e.TurnoId!.Value, new CerrarTurnoCajaRequest { Observacion = "  Todo en orden  " });

        Assert.Equal(EstadoTurnoCaja.Cerrado, cerrado.Estado);
        Assert.NotNull(cerrado.FechaHoraCierre);
        Assert.Equal("Todo en orden", cerrado.ObservacionCierre);
    }

    [Fact]
    public async Task No_se_cierra_dos_veces_el_mismo_turno()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await RegistrarArqueoExactoAsync(e);
        await Turnos.CerrarAsync(e.TurnoId!.Value, new CerrarTurnoCajaRequest());

        await Assert.ThrowsAsync<ConflictException>(() =>
            Turnos.CerrarAsync(e.TurnoId!.Value, new CerrarTurnoCajaRequest()));
    }

    [Fact]
    public async Task Un_cobro_posterior_al_arqueo_obliga_a_repetirlo_antes_de_cerrar()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var arqueo = await RegistrarArqueoExactoAsync(e);

        // Un cobro confirmado después del arqueo (se fecha un minuto más tarde para no depender del reloj)
        var venta = await _app.Get<IVentaService>().CrearAsync(new CreateVentaRequest
        {
            AdmisionId = e.AdmisionId,
            PacienteId = e.PacienteId,
            VendedorId = e.EmpleadoId,
            MonedaId = e.MonedaId,
            Fecha = DateTime.UtcNow,
            Detalles = [new VentaDetalleRequest { ServicioId = e.ServicioId, Cantidad = 1m, PrecioUnitario = 25m }],
            Pagadores = [new VentaPagadorRequest { Tipo = TipoPagador.Paciente, Monto = 25m }]
        });
        _app.Db.Cobros.Add(new Cobro
        {
            Numero = "COB-X",
            TurnoCajaId = e.TurnoId!.Value,
            VentaPagadorId = venta.Pagadores.Single().Id,
            FechaHora = arqueo.FechaHora.AddMinutes(1),
            Total = 25m,
            Estado = EstadoCobro.Confirmado
        });
        await _app.Db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<ConflictException>(() =>
            Turnos.CerrarAsync(e.TurnoId!.Value, new CerrarTurnoCajaRequest()));

        Assert.Contains("cobros posteriores al arqueo", error.Message);
    }

    [Fact]
    public async Task El_resumen_de_cierre_refleja_el_arqueo_registrado()
    {
        var e = await EscenarioClinica.CrearAsync(_app, montoInicial: 10m);
        await CobrarVentaAsync(e, 90m);
        await Arqueos.RegistrarAsync(new RegistrarArqueoCajaRequest
        {
            TurnoCajaId = e.TurnoId!.Value,
            Observacion = "Faltan 2",
            Detalles = [new ArqueoCajaDetalleRequest { MetodoPagoId = e.EfectivoId, MonedaId = e.MonedaId, MontoContado = 98m }]
        });

        var resumen = await Turnos.ObtenerResumenCierreAsync(e.TurnoId!.Value);

        Assert.Equal(10m, resumen.MontoInicial);
        Assert.Equal(100m, resumen.TotalEsperado);
        Assert.Equal(98m, resumen.TotalContado);
        Assert.Equal(-2m, resumen.Diferencia);
        Assert.Equal("Faltan 2", resumen.ObservacionArqueo);
    }

    private async Task<int> CrearEmpleadoAsync(string nombres, string apellido, string documento)
    {
        var persona = new Persona { Nombres = nombres, ApellidoPaterno = apellido, TipoDocumento = "CI", NumeroDocumento = documento };
        _app.Db.Personas.Add(persona);
        await _app.Db.SaveChangesAsync();

        var empleado = new Empleado { PersonaId = persona.Id };
        _app.Db.Add(empleado);
        await _app.Db.SaveChangesAsync();

        return empleado.Id;
    }
}
