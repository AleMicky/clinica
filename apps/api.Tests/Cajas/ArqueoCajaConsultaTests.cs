using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Cajas;

/// <summary>
/// Fijan el comportamiento de consulta de arqueos (listado, filtros, visibilidad por usuario y detalle)
/// para poder reorganizar el servicio sin cambiar sus reglas.
/// </summary>
public sealed class ArqueoCajaConsultaTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private IArqueoCajaService Arqueos => _app.Get<IArqueoCajaService>();

    private async Task<(EscenarioClinica Escenario, ArqueoCajaResponse Arqueo)> ArqueoRegistradoAsync(
        decimal montoInicial = 40m, string? observacion = null)
    {
        var e = await EscenarioClinica.CrearAsync(_app, montoInicial: montoInicial);
        var resumen = await Arqueos.ObtenerResumenAsync(e.TurnoId!.Value);
        var arqueo = await Arqueos.RegistrarAsync(new RegistrarArqueoCajaRequest
        {
            TurnoCajaId = e.TurnoId.Value,
            Observacion = observacion,
            Detalles = resumen.Detalles
                .Select(d => new ArqueoCajaDetalleRequest
                {
                    MetodoPagoId = d.MetodoPagoId, MonedaId = d.MonedaId, MontoContado = d.MontoEsperado - 5m
                })
                .ToList()
        });
        return (e, arqueo);
    }

    [Fact]
    public async Task Obtener_devuelve_el_arqueo_con_turno_caja_empleado_y_detalles()
    {
        var (e, registrado) = await ArqueoRegistradoAsync(observacion: "  Cierre normal ");

        var arqueo = await Arqueos.ObtenerAsync(registrado.Id);

        Assert.Equal(e.TurnoId, arqueo.TurnoCaja?.Id);
        Assert.Equal("Cierre normal", arqueo.Observacion);
        Assert.Equal(40m, arqueo.TotalEsperado);
        Assert.Equal(35m, arqueo.TotalContado);
        Assert.Equal(-5m, arqueo.Diferencia);
        var detalle = Assert.Single(arqueo.Detalles);
        Assert.Equal(e.EfectivoId, detalle.MetodoPagoId);
        Assert.Equal(-5m, detalle.Diferencia);
        Assert.NotNull(arqueo.TurnoCaja?.Caja);
        Assert.Equal("CAJA-01", arqueo.TurnoCaja!.Caja!.Codigo);
        Assert.Contains("Ana", arqueo.TurnoCaja.Empleado!.NombreCompleto);
    }

    [Fact]
    public async Task Obtener_un_arqueo_inexistente_es_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Arqueos.ObtenerAsync(999));
    }

    [Fact]
    public async Task Listar_filtra_por_turno_y_busca_por_caja_u_observacion()
    {
        var (e, _) = await ArqueoRegistradoAsync(observacion: "Faltante menor");

        var todos = await Arqueos.ListarAsync(new PaginationRequest(), null);
        var porTurno = await Arqueos.ListarAsync(new PaginationRequest(), null, e.TurnoId);
        var otroTurno = await Arqueos.ListarAsync(new PaginationRequest(), null, e.TurnoId + 1);
        var porCodigo = await Arqueos.ListarAsync(new PaginationRequest(), "CAJA-01");
        var porObservacion = await Arqueos.ListarAsync(new PaginationRequest(), " Faltante ");
        var sinCoincidencia = await Arqueos.ListarAsync(new PaginationRequest(), "ZZZ");

        Assert.Single(todos.Items);
        Assert.Single(porTurno.Items);
        Assert.Empty(otroTurno.Items);
        Assert.Single(porCodigo.Items);
        Assert.Single(porObservacion.Items);
        Assert.Empty(sinCoincidencia.Items);
        Assert.Equal(1, todos.TotalItems);
    }

    [Fact]
    public async Task Un_cajero_sin_perfil_de_administrador_solo_ve_sus_propios_arqueos()
    {
        await ArqueoRegistradoAsync();
        var anaId = await _app.Db.Users.Where(u => u.UserName == "ana").Select(u => u.Id).SingleAsync();

        _app.User.IsAdministradorCaja = false;
        _app.User.UserId = anaId;
        var propios = await Arqueos.ListarAsync(new PaginationRequest(), null);

        _app.User.UserId = anaId + 100;
        var ajenos = await Arqueos.ListarAsync(new PaginationRequest(), null);

        Assert.Single(propios.Items);
        Assert.Empty(ajenos.Items);
    }

    [Fact]
    public async Task Un_administrador_con_solo_propio_ve_los_suyos_y_sin_perfil_de_empleado_ve_todo()
    {
        await ArqueoRegistradoAsync();
        var anaId = await _app.Db.Users.Where(u => u.UserName == "ana").Select(u => u.Id).SingleAsync();

        _app.User.UserId = anaId;
        var propios = await Arqueos.ListarAsync(new PaginationRequest(), null, soloPropio: true);

        // Un administrador que no es empleado no queda restringido por "solo propio".
        _app.User.UserId = anaId + 100;
        var sinPerfil = await Arqueos.ListarAsync(new PaginationRequest(), null, soloPropio: true);

        Assert.Single(propios.Items);
        Assert.Single(sinPerfil.Items);
    }
}
