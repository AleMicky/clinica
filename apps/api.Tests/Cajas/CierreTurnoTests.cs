using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Services;
using Clinica.Api.Modules.Cajas.Cobro.Dtos;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.Cobro.Services;
using Clinica.Api.Modules.Cajas.DevolucionCobro.Dtos;
using Clinica.Api.Modules.Cajas.DevolucionCobro.Services;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Cajas.TurnoCaja.Services;
using Clinica.Api.Modules.Ventas.Venta.Dtos;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Modules.Ventas.Venta.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Cajas;

/// <summary>El arqueo debe seguir vigente al cerrar: si algo cambió después de contar, se repite.</summary>
public sealed class CierreTurnoTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private ITurnoCajaService Turnos => _app.Get<ITurnoCajaService>();
    private IArqueoCajaService Arqueos => _app.Get<IArqueoCajaService>();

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

    private async Task<int> CobrarAsync(EscenarioClinica e, decimal total)
    {
        var id = await GenerarCobroAsync(e, total);
        await ConfirmarAsync(e, id, total);
        return id;
    }

    private async Task RegistrarArqueoExactoAsync(EscenarioClinica e)
    {
        var resumen = await Arqueos.ObtenerResumenAsync(e.TurnoId!.Value);

        await Arqueos.RegistrarAsync(new RegistrarArqueoCajaRequest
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

    private Task CerrarAsync(EscenarioClinica e) =>
        Turnos.CerrarAsync(e.TurnoId!.Value, new CerrarTurnoCajaRequest());

    [Fact]
    public async Task Confirmar_un_cobro_fecha_el_ingreso_a_caja_en_la_confirmacion()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var id = await GenerarCobroAsync(e, 100m);
        var generado = (await _app.Db.Cobros.AsNoTracking().SingleAsync(c => c.Id == id)).FechaHora;

        await ConfirmarAsync(e, id, 100m);

        var confirmado = (await _app.Db.Cobros.AsNoTracking().SingleAsync(c => c.Id == id)).FechaHora;
        Assert.True(confirmado > generado);
    }

    [Fact]
    public async Task Un_cobro_generado_antes_del_arqueo_y_confirmado_despues_impide_cerrar()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var id = await GenerarCobroAsync(e, 100m);

        // El pendiente no cuenta en el arqueo, y tampoco se puede cerrar mientras siga pendiente.
        await RegistrarArqueoExactoAsync(e);
        var pendiente = await Assert.ThrowsAsync<ConflictException>(() => CerrarAsync(e));
        Assert.Contains("pendiente", pendiente.Message);

        await ConfirmarAsync(e, id, 100m);
        var posterior = await Assert.ThrowsAsync<ConflictException>(() => CerrarAsync(e));
        Assert.Contains("cobros posteriores al arqueo", posterior.Message);

        await RegistrarArqueoExactoAsync(e);
        await CerrarAsync(e);

        var turno = await _app.Db.TurnosCaja.AsNoTracking().SingleAsync(t => t.Id == e.TurnoId!.Value);
        Assert.Equal(EstadoTurnoCaja.Cerrado, turno.Estado);
    }

    [Fact]
    public async Task Un_cobro_pendiente_impide_cerrar_el_turno_y_su_resumen_de_cierre()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await GenerarCobroAsync(e, 100m);
        await RegistrarArqueoExactoAsync(e);

        await Assert.ThrowsAsync<ConflictException>(() => Turnos.ObtenerResumenCierreAsync(e.TurnoId!.Value));
    }

    [Fact]
    public async Task Anular_un_cobro_despues_del_arqueo_obliga_a_repetirlo()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var id = await CobrarAsync(e, 100m);
        await RegistrarArqueoExactoAsync(e);

        await _app.Get<ICobroService>().AnularAsync(id, new AnularCobroRequest { MotivoAnulacion = "error" });

        await Assert.ThrowsAsync<ConflictException>(() => CerrarAsync(e));

        await RegistrarArqueoExactoAsync(e);
        await CerrarAsync(e);
    }

    [Fact]
    public async Task Una_devolucion_despues_del_arqueo_obliga_a_repetirlo()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var id = await CobrarAsync(e, 100m);
        await RegistrarArqueoExactoAsync(e);

        await _app.Get<IDevolucionCobroService>().CrearAsync(new CreateDevolucionCobroRequest
        {
            CobroId = id, MetodoPagoId = e.EfectivoId, MonedaId = e.MonedaId, Monto = 10m, Motivo = "ajuste"
        });

        var error = await Assert.ThrowsAsync<ConflictException>(() => CerrarAsync(e));
        Assert.Contains("posteriores al arqueo", error.Message);

        await RegistrarArqueoExactoAsync(e);
        await CerrarAsync(e);
    }

    [Fact]
    public async Task Sin_cambios_despues_del_arqueo_el_turno_cierra()
    {
        var e = await EscenarioClinica.CrearAsync(_app, montoInicial: 20m);
        await CobrarAsync(e, 100m);
        await RegistrarArqueoExactoAsync(e);

        var turno = await Turnos.CerrarAsync(e.TurnoId!.Value, new CerrarTurnoCajaRequest());

        Assert.Equal(EstadoTurnoCaja.Cerrado, turno.Estado);
    }
}
