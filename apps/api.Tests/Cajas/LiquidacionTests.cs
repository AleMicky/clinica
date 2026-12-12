using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Services;
using Clinica.Api.Modules.Cajas.Liquidacion.Dtos;
using Clinica.Api.Modules.Cajas.Liquidacion.Entity;
using Clinica.Api.Modules.Cajas.Liquidacion.Services;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Tests.Infrastructure;

namespace Clinica.Api.Tests.Cajas;

public sealed class LiquidacionTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private ILiquidacionService Liquidaciones => _app.Get<ILiquidacionService>();

    /// <summary>Arquea (con un monto inicial) y, si se pide, cierra el turno del escenario.</summary>
    private async Task<EscenarioClinica> TurnoArqueadoAsync(bool cerrar = true)
    {
        var e = await EscenarioClinica.CrearAsync(_app, montoInicial: 100m);
        var resumen = await _app.Get<IArqueoCajaService>().ObtenerResumenAsync(e.TurnoId!.Value);

        await _app.Get<IArqueoCajaService>().RegistrarAsync(new RegistrarArqueoCajaRequest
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

        if (cerrar)
            await _app.Get<ITurnoCajaService>().CerrarAsync(e.TurnoId.Value, new CerrarTurnoCajaRequest());

        return e;
    }

    [Fact]
    public async Task Crear_una_liquidacion_toma_el_total_contado_del_arqueo_y_queda_pendiente()
    {
        var e = await TurnoArqueadoAsync();

        var liq = await Liquidaciones.CrearAsync(new CrearLiquidacionRequest { TurnoCajaId = e.TurnoId!.Value });

        Assert.Equal(EstadoLiquidacion.Pendiente, liq.Estado);
        Assert.Equal(100m, liq.MontoArqueado);
        Assert.Null(liq.MontoRecibido);
        Assert.StartsWith("LIQ", liq.Numero);
    }

    [Fact]
    public async Task No_se_liquida_un_turno_abierto()
    {
        var e = await TurnoArqueadoAsync(cerrar: false);

        await Assert.ThrowsAsync<ConflictException>(() =>
            Liquidaciones.CrearAsync(new CrearLiquidacionRequest { TurnoCajaId = e.TurnoId!.Value }));
    }

    [Fact]
    public async Task Un_turno_no_puede_tener_dos_liquidaciones_vigentes_pero_si_tras_anular()
    {
        var e = await TurnoArqueadoAsync();
        var primera = await Liquidaciones.CrearAsync(new CrearLiquidacionRequest { TurnoCajaId = e.TurnoId!.Value });

        await Assert.ThrowsAsync<ConflictException>(() =>
            Liquidaciones.CrearAsync(new CrearLiquidacionRequest { TurnoCajaId = e.TurnoId.Value }));

        await Liquidaciones.AnularAsync(primera.Id, new AnularLiquidacionRequest { Motivo = "Error de captura" });
        var segunda = await Liquidaciones.CrearAsync(new CrearLiquidacionRequest { TurnoCajaId = e.TurnoId.Value });

        Assert.NotEqual(primera.Id, segunda.Id);
    }

    [Fact]
    public async Task Liquidar_registra_monto_recibido_y_diferencia()
    {
        var e = await TurnoArqueadoAsync();
        var liq = await Liquidaciones.CrearAsync(new CrearLiquidacionRequest { TurnoCajaId = e.TurnoId!.Value });

        var liquidada = await Liquidaciones.LiquidarAsync(liq.Id, new ConfirmarLiquidacionRequest { MontoRecibido = 95m });

        Assert.Equal(EstadoLiquidacion.Liquidada, liquidada.Estado);
        Assert.Equal(95m, liquidada.MontoRecibido);
        Assert.Equal(-5m, liquidada.Diferencia);
        Assert.NotNull(liquidada.FechaLiquidacion);

        await Assert.ThrowsAsync<ConflictException>(() =>
            Liquidaciones.LiquidarAsync(liq.Id, new ConfirmarLiquidacionRequest { MontoRecibido = 100m }));
    }

    [Fact]
    public async Task Los_turnos_por_liquidar_excluyen_los_que_ya_tienen_liquidacion_vigente()
    {
        var e = await TurnoArqueadoAsync();

        Assert.Single(await Liquidaciones.ListarTurnosPorLiquidarAsync());

        await Liquidaciones.CrearAsync(new CrearLiquidacionRequest { TurnoCajaId = e.TurnoId!.Value });

        Assert.Empty(await Liquidaciones.ListarTurnosPorLiquidarAsync());
    }

    [Fact]
    public async Task Listar_filtra_por_estado()
    {
        var e = await TurnoArqueadoAsync();
        await Liquidaciones.CrearAsync(new CrearLiquidacionRequest { TurnoCajaId = e.TurnoId!.Value });

        var pendientes = await Liquidaciones.ListarAsync(new PaginationRequest(), null, EstadoLiquidacion.Pendiente);
        var liquidadas = await Liquidaciones.ListarAsync(new PaginationRequest(), null, EstadoLiquidacion.Liquidada);

        Assert.Single(pendientes.Items);
        Assert.Empty(liquidadas.Items);
    }
}
