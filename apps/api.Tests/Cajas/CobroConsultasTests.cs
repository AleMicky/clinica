using Clinica.Api.Modules.Cajas.Cobro.Dtos;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.Cobro.Services;
using Clinica.Api.Modules.Ventas.Venta.Dtos;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Modules.Ventas.Venta.Services;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Cajas;

/// <summary>Listado, métricas y exportación de cobros: visibilidad por usuario y filtros.</summary>
public sealed class CobroConsultasTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private ICobroService Cobros => _app.Get<ICobroService>();
    private ICobroReporteService Reportes => _app.Get<ICobroReporteService>();

    private static readonly PaginationRequest Pagina = new() { Page = 1, PageSize = 20 };

    private async Task<CobroResponse> CrearCobroAsync(EscenarioClinica e, decimal total, bool confirmar)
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
        var cobro = await Cobros.GenerarDesdeVentaAsync(new GenerarCobroDesdeVentaRequest
        {
            VentaPagadorId = venta.Pagadores.Single().Id,
            CajaId = e.CajaId
        });

        return confirmar
            ? await Cobros.ConfirmarAsync(cobro.Id, new ConfirmarCobroRequest
            {
                Detalles = [new CobroDetalleRequest { MetodoPagoId = e.EfectivoId, MonedaId = e.MonedaId, Monto = total }]
            })
            : cobro;
    }

    [Fact]
    public async Task El_listado_filtra_por_estado_y_busca_por_numero()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var confirmado = await CrearCobroAsync(e, 100m, confirmar: true);
        await CrearCobroAsync(e, 50m, confirmar: false);

        var todos = await Cobros.ListarAsync(Pagina, null);
        var soloConfirmados = await Cobros.ListarAsync(Pagina, null, EstadoCobro.Confirmado);
        var porNumero = await Cobros.ListarAsync(Pagina, confirmado.Numero);

        Assert.Equal(2, todos.TotalItems);
        Assert.Equal(confirmado.Id, Assert.Single(soloConfirmados.Items).Id);
        Assert.Equal(confirmado.Id, Assert.Single(porNumero.Items).Id);
    }

    [Fact]
    public async Task El_listado_pagina_y_ordena_del_mas_reciente_al_mas_antiguo()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        for (var i = 0; i < 3; i++) await CrearCobroAsync(e, 10m + i, confirmar: false);

        var primera = await Cobros.ListarAsync(new PaginationRequest { Page = 1, PageSize = 2 }, null);

        Assert.Equal(3, primera.TotalItems);
        Assert.Equal(2, primera.Items.Count);
        Assert.True(primera.Items.First().Id > primera.Items.Last().Id);
    }

    [Fact]
    public async Task Un_cajero_sin_empleado_no_ve_nada_y_un_cajero_con_empleado_ve_los_suyos()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await CrearCobroAsync(e, 100m, confirmar: true);
        _app.User.IsAdministradorCaja = false;

        _app.User.UserId = 9999;
        Assert.Equal(0, (await Cobros.ListarAsync(Pagina, null)).TotalItems);
        Assert.Equal(0, (await Reportes.ObtenerMetricasAsync()).TotalCobros);
        Assert.Empty(await Reportes.ExportarExcelAsync(null));

        _app.User.UserId = (await _app.Db.Users.SingleAsync(u => u.UserName == "ana")).Id;
        Assert.Equal(1, (await Cobros.ListarAsync(Pagina, null)).TotalItems);
        Assert.Equal(1, (await Reportes.ObtenerMetricasAsync()).TotalCobros);
        Assert.NotEmpty(await Reportes.ExportarExcelAsync(null));
    }

    [Fact]
    public async Task Sin_usuario_autenticado_se_rechaza_el_acceso()
    {
        await EscenarioClinica.CrearAsync(_app);
        _app.User.UserId = null;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Cobros.ListarAsync(Pagina, null));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Reportes.ObtenerMetricasAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Reportes.ExportarExcelAsync(null));
    }

    [Fact]
    public async Task Las_metricas_cuentan_por_estado_y_suman_montos()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await CrearCobroAsync(e, 100m, confirmar: true);
        await CrearCobroAsync(e, 60m, confirmar: true);
        await CrearCobroAsync(e, 40m, confirmar: false);

        var m = await Reportes.ObtenerMetricasAsync();

        Assert.Equal(3, m.TotalCobros);
        Assert.Equal(2, m.Completados);
        Assert.Equal(1, m.PendientesCobro);
        Assert.Equal(160m, m.TotalMontoCobrado);
        // El total de un cobro solo se fija al confirmarlo: uno registrado aún no aporta monto pendiente.
        Assert.Equal(0m, m.TotalMontoPendiente);
    }

    [Fact]
    public async Task Las_metricas_respetan_el_rango_de_fechas()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await CrearCobroAsync(e, 100m, confirmar: true);

        var manana = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var futuras = await Reportes.ObtenerMetricasAsync(fechaDesde: manana);
        var hasta = await Reportes.ObtenerMetricasAsync(fechaHasta: manana);

        Assert.Equal(0, futuras.TotalCobros);
        Assert.Equal(1, hasta.TotalCobros);
    }

    [Fact]
    public async Task Exportar_a_excel_respeta_el_filtro_de_estado()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await CrearCobroAsync(e, 100m, confirmar: true);

        var todos = await Reportes.ExportarExcelAsync(null);
        var anulados = await Reportes.ExportarExcelAsync(null, EstadoCobro.Anulado);

        Assert.Equal((byte)'P', todos[0]);
        Assert.True(todos.Length > anulados.Length);
    }
}
