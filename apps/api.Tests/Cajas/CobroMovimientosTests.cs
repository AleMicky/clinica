using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Services;
using Clinica.Api.Modules.Cajas.Cobro.Dtos;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.Cobro.Services;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Parametros.Moneda.Entity;
using Clinica.Api.Modules.Ventas.Venta.Dtos;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Modules.Ventas.Venta.Services;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Cajas;

/// <summary>Movimientos de caja de un cobro (mixto en varias monedas) y cobros que quedaron pendientes.</summary>
public sealed class CobroMovimientosTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private ICobroService Cobros => _app.Get<ICobroService>();

    private async Task<int> CrearVentaAsync(EscenarioClinica e, decimal total)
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

        return venta.Pagadores.Single().Id;
    }

    private Task<CobroResponse> GenerarAsync(EscenarioClinica e, int pagadorId) =>
        Cobros.GenerarDesdeVentaAsync(new GenerarCobroDesdeVentaRequest { VentaPagadorId = pagadorId, CajaId = e.CajaId });

    private async Task<(int CobroId, string Numero, int DolarId)> CobrarMixtoAsync(EscenarioClinica e)
    {
        var dolar = new Moneda { Codigo = "USD", Nombre = "Dólar", Simbolo = "$" };
        _app.Db.Monedas.Add(dolar);
        await _app.Db.SaveChangesAsync();

        // 170 en total: 100 en moneda base y 10 dólares a 7.
        var pagadorId = await CrearVentaAsync(e, 170m);
        var cobro = await GenerarAsync(e, pagadorId);

        var confirmado = await Cobros.ConfirmarAsync(cobro.Id, new ConfirmarCobroRequest
        {
            Detalles =
            [
                new CobroDetalleRequest { MetodoPagoId = e.EfectivoId, MonedaId = e.MonedaId, Monto = 100m },
                new CobroDetalleRequest { MetodoPagoId = e.EfectivoId, MonedaId = dolar.Id, Monto = 10m, TipoCambio = 7m }
            ]
        });

        return (cobro.Id, confirmado.Numero, dolar.Id);
    }

    [Fact]
    public async Task Un_cobro_mixto_registra_un_ingreso_por_cada_moneda()
    {
        var e = await EscenarioClinica.CrearAsync(_app);

        var (_, numero, dolarId) = await CobrarMixtoAsync(e);

        var entradas = await _app.Db.MovimientosCaja
            .AsNoTracking()
            .Where(m => m.Referencia == numero && m.NaturalezaAplicada == "ENTRADA")
            .ToListAsync();

        Assert.Equal(2, entradas.Count);
        Assert.All(entradas, m => Assert.True(m.EsAutomatico));

        var bs = entradas.Single(m => m.MonedaId == e.MonedaId);
        Assert.Equal((100m, 1m, 100m), (bs.Monto, bs.TipoCambio, bs.MontoMonedaBase));

        var usd = entradas.Single(m => m.MonedaId == dolarId);
        Assert.Equal((10m, 7m, 70m), (usd.Monto, usd.TipoCambio, usd.MontoMonedaBase));

        Assert.Equal(170m, entradas.Sum(m => m.MontoMonedaBase));
    }

    [Fact]
    public async Task Anular_un_cobro_mixto_revierte_cada_moneda()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var (cobroId, numero, dolarId) = await CobrarMixtoAsync(e);

        await Cobros.AnularAsync(cobroId, new AnularCobroRequest { MotivoAnulacion = "error" });

        var salidas = await _app.Db.MovimientosCaja
            .AsNoTracking()
            .Where(m => m.Referencia == numero && m.NaturalezaAplicada == "SALIDA")
            .ToListAsync();

        Assert.Equal(2, salidas.Count);
        Assert.Equal(100m, salidas.Single(m => m.MonedaId == e.MonedaId).Monto);
        Assert.Equal(10m, salidas.Single(m => m.MonedaId == dolarId).Monto);
        Assert.Equal(170m, salidas.Sum(m => m.MontoMonedaBase));
    }

    [Fact]
    public async Task Un_cobro_pendiente_de_un_turno_cerrado_se_reemplaza_por_uno_en_el_turno_vigente()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var pagadorId = await CrearVentaAsync(e, 100m);
        var viejo = await GenerarAsync(e, pagadorId);

        // El turno se cierra por fuera del flujo normal y se abre otro en la misma caja.
        var turnoViejo = await _app.Db.TurnosCaja.SingleAsync(t => t.Id == e.TurnoId!.Value);
        turnoViejo.Estado = EstadoTurnoCaja.Cerrado;
        turnoViejo.FechaHoraCierre = DateTime.UtcNow;
        var turnoNuevo = new TurnoCaja
        {
            CajaId = e.CajaId,
            EmpleadoId = e.EmpleadoId,
            FechaHoraApertura = DateTime.UtcNow,
            Estado = EstadoTurnoCaja.Abierto
        };
        _app.Db.TurnosCaja.Add(turnoNuevo);
        await _app.Db.SaveChangesAsync();

        var nuevo = await GenerarAsync(e, pagadorId);

        Assert.NotEqual(viejo.Id, nuevo.Id);
        Assert.Equal(turnoNuevo.Id, nuevo.TurnoCaja!.Id);

        var anulado = await _app.Db.Cobros.AsNoTracking().SingleAsync(c => c.Id == viejo.Id);
        Assert.Equal(EstadoCobro.Anulado, anulado.Estado);
        Assert.NotNull(anulado.MotivoAnulacion);

        // Y el nuevo sí se puede confirmar.
        await Cobros.ConfirmarAsync(nuevo.Id, new ConfirmarCobroRequest
        {
            Detalles = [new CobroDetalleRequest { MetodoPagoId = e.EfectivoId, MonedaId = e.MonedaId, Monto = 100m }]
        });
    }

    [Fact]
    public async Task Un_cobro_pendiente_de_un_turno_abierto_se_reutiliza()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var pagadorId = await CrearVentaAsync(e, 100m);

        var primero = await GenerarAsync(e, pagadorId);
        var segundo = await GenerarAsync(e, pagadorId);

        Assert.Equal(primero.Id, segundo.Id);
    }

    [Fact]
    public async Task El_arqueo_de_un_cobro_mixto_se_cuenta_en_cada_moneda_y_totaliza_en_base()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var (_, _, dolarId) = await CobrarMixtoAsync(e);
        var arqueos = _app.Get<IArqueoCajaService>();

        var resumen = await arqueos.ObtenerResumenAsync(e.TurnoId!.Value);

        // Se cuentan 100 bolivianos y 10 dólares físicos, no 70 "dólares".
        var bs = resumen.Detalles.Single(d => d.MonedaId == e.MonedaId);
        var usd = resumen.Detalles.Single(d => d.MonedaId == dolarId);
        Assert.Equal(100m, bs.MontoEsperado);
        Assert.Equal(10m, usd.MontoEsperado);
        Assert.Equal(7m, usd.TipoCambio);
        Assert.Equal(70m, usd.MontoEsperadoBase);
        Assert.Equal(170m, resumen.TotalEsperado);

        // Faltan 2 dólares: la diferencia total es -14 en moneda base.
        var arqueo = await arqueos.RegistrarAsync(new RegistrarArqueoCajaRequest
        {
            TurnoCajaId = e.TurnoId.Value,
            Detalles =
            [
                new ArqueoCajaDetalleRequest { MetodoPagoId = e.EfectivoId, MonedaId = e.MonedaId, MontoContado = 100m },
                new ArqueoCajaDetalleRequest { MetodoPagoId = e.EfectivoId, MonedaId = dolarId, MontoContado = 8m }
            ]
        });

        Assert.Equal(170m, arqueo.TotalEsperado);
        Assert.Equal(156m, arqueo.TotalContado);
        Assert.Equal(-14m, arqueo.Diferencia);
    }
}
