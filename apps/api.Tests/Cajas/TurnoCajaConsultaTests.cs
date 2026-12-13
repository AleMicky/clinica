using Clinica.Api.Modules.Cajas.Caja.Entity;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Cajas.TurnoCaja.Services;
using Clinica.Api.Modules.RecursosHumanos.Empleado.Entity;
using Clinica.Api.Modules.Seguridad.Personas.Entity;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Cajas;

/// <summary>
/// Fijan el comportamiento de consulta y mantenimiento de turnos (listados, sesión del usuario,
/// altas, ediciones y bajas) para poder reorganizar el servicio sin cambiar sus reglas.
/// </summary>
public sealed class TurnoCajaConsultaTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private ITurnoCajaService Turnos => _app.Get<ITurnoCajaService>();

    private async Task<int> AnaIdAsync() =>
        await _app.Db.Users.Where(u => u.UserName == "ana").Select(u => u.Id).SingleAsync();

    private async Task<Caja> NuevaCajaAsync(string codigo)
    {
        var caja = new Caja { Codigo = codigo, Nombre = $"Caja {codigo}" };
        _app.Db.Cajas.Add(caja);
        await _app.Db.SaveChangesAsync();
        return caja;
    }

    private async Task<Empleado> NuevoEmpleadoAsync(string nombres)
    {
        var persona = new Persona
        {
            Nombres = nombres, ApellidoPaterno = "Prueba", ApellidoMaterno = "X",
            NumeroDocumento = $"DOC-{nombres}", TipoDocumento = "CI"
        };
        _app.Db.Personas.Add(persona);
        await _app.Db.SaveChangesAsync();
        var empleado = new Empleado { PersonaId = persona.Id };
        _app.Db.Empleados.Add(empleado);
        await _app.Db.SaveChangesAsync();
        return empleado;
    }

    [Fact]
    public async Task Obtener_devuelve_caja_y_empleado_o_not_found()
    {
        var e = await EscenarioClinica.CrearAsync(_app, montoInicial: 25m);

        var turno = await Turnos.ObtenerAsync(e.TurnoId!.Value);

        Assert.Equal("CAJA-01", turno.Caja?.Codigo);
        Assert.Contains("Ana", turno.Empleado?.NombreCompleto);
        Assert.Equal(25m, turno.MontoInicial);
        Assert.Equal(EstadoTurnoCaja.Abierto, turno.Estado);
        await Assert.ThrowsAsync<NotFoundException>(() => Turnos.ObtenerAsync(999));
    }

    [Fact]
    public async Task Listar_filtra_por_caja_y_empleado_y_busca_por_caja_o_nombre()
    {
        var e = await EscenarioClinica.CrearAsync(_app);

        var todos = await Turnos.ListarAsync(new PaginationRequest(), null);
        var porCaja = await Turnos.ListarAsync(new PaginationRequest(), null, e.CajaId);
        var otraCaja = await Turnos.ListarAsync(new PaginationRequest(), null, e.CajaId + 1);
        var porEmpleado = await Turnos.ListarAsync(new PaginationRequest(), null, null, e.EmpleadoId);
        var porCodigo = await Turnos.ListarAsync(new PaginationRequest(), " CAJA-01 ");
        var porNombre = await Turnos.ListarAsync(new PaginationRequest(), "Ana");
        var sinCoincidencia = await Turnos.ListarAsync(new PaginationRequest(), "ZZZ");

        Assert.Single(todos.Items);
        Assert.Single(porCaja.Items);
        Assert.Empty(otraCaja.Items);
        Assert.Single(porEmpleado.Items);
        Assert.Single(porCodigo.Items);
        Assert.Single(porNombre.Items);
        Assert.Empty(sinCoincidencia.Items);
    }

    [Fact]
    public async Task Listar_mis_turnos_restringe_a_los_propios_salvo_administrador()
    {
        await EscenarioClinica.CrearAsync(_app);
        var anaId = await AnaIdAsync();

        _app.User.IsAdministradorCaja = false;
        _app.User.UserId = anaId;
        var propios = await Turnos.ListarMisTurnosAsync(new PaginationRequest(), null);

        _app.User.UserId = anaId + 100;
        var ajeno = await Turnos.ListarMisTurnosAsync(new PaginationRequest(), null);

        _app.User.IsAdministradorCaja = true;
        var administrador = await Turnos.ListarMisTurnosAsync(new PaginationRequest(), null);
        var adminSoloPropio = await Turnos.ListarMisTurnosAsync(new PaginationRequest(), null, soloPropio: true);

        _app.User.UserId = anaId;
        var adminComoCajero = await Turnos.ListarMisTurnosAsync(new PaginationRequest(), null, soloPropio: true);

        Assert.Single(propios.Items);
        Assert.Empty(ajeno.Items);
        Assert.Single(administrador.Items);
        Assert.Single(adminSoloPropio.Items); // sin ficha de empleado no se restringe
        Assert.Single(adminComoCajero.Items);
    }

    [Fact]
    public async Task Listar_mis_turnos_sin_usuario_autenticado_lanza_no_autorizado()
    {
        await EscenarioClinica.CrearAsync(_app);
        _app.User.UserId = null;

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            Turnos.ListarMisTurnosAsync(new PaginationRequest(), null));
    }

    [Fact]
    public async Task Mi_sesion_informa_usuario_empleado_y_turno_abierto()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        _app.User.UserId = await AnaIdAsync();

        var sesion = await Turnos.ObtenerMiSesionAsync();

        Assert.Equal("ana", sesion.UserName);
        Assert.Contains("Ana", sesion.NombreCompleto);
        Assert.True(sesion.EsAdministrador);
        Assert.Equal(e.EmpleadoId, sesion.Empleado?.Id);
        Assert.Equal(e.TurnoId, sesion.TurnoAbierto?.Id);
    }

    [Fact]
    public async Task Mi_sesion_sin_ficha_de_empleado_no_trae_empleado_ni_turno()
    {
        await EscenarioClinica.CrearAsync(_app);
        var persona = new Persona
        {
            Nombres = "Luis", ApellidoPaterno = "Admin", ApellidoMaterno = "Y",
            NumeroDocumento = "DOC-LUIS", TipoDocumento = "CI"
        };
        _app.Db.Personas.Add(persona);
        await _app.Db.SaveChangesAsync();
        var usuario = new Clinica.Api.Modules.Seguridad.Usuarios.Entity.Usuario
            { UserName = "luis", Email = "luis@clinica.local", PersonaId = persona.Id, Activo = true };
        _app.Db.Users.Add(usuario);
        await _app.Db.SaveChangesAsync();
        _app.User.UserId = usuario.Id;

        var sesion = await Turnos.ObtenerMiSesionAsync();

        Assert.Null(sesion.Empleado);
        Assert.Null(sesion.TurnoAbierto);
        Assert.Equal("Luis Admin Y", sesion.NombreCompleto);
    }

    [Fact]
    public async Task Abrir_mi_turno_usa_el_empleado_del_usuario_y_exige_ficha()
    {
        var e = await EscenarioClinica.CrearAsync(_app, conTurnoAbierto: false);
        _app.User.UserId = await AnaIdAsync();

        var turno = await Turnos.AbrirMiTurnoAsync(new AbrirMiTurnoCajaRequest
            { CajaId = e.CajaId, MontoInicial = 15m, Observacion = "  Apertura " });

        Assert.Equal(e.EmpleadoId, turno.Empleado?.Id);
        Assert.Equal("Apertura", turno.ObservacionApertura);
        Assert.Equal(15m, turno.MontoInicial);

        _app.User.UserId = 99999;
        await Assert.ThrowsAsync<BusinessException>(() => Turnos.AbrirMiTurnoAsync(
            new AbrirMiTurnoCajaRequest { CajaId = e.CajaId, MontoInicial = 0m }));
        _app.User.UserId = null;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Turnos.AbrirMiTurnoAsync(
            new AbrirMiTurnoCajaRequest { CajaId = e.CajaId }));
    }

    [Fact]
    public async Task El_turno_abierto_se_busca_por_empleado_o_por_caja()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var otraCaja = await NuevaCajaAsync("CAJA-02");

        Assert.Equal(e.TurnoId, (await Turnos.ObtenerTurnoAbiertoEmpleadoAsync(e.EmpleadoId))?.Id);
        Assert.Equal(e.TurnoId, (await Turnos.ObtenerTurnoAbiertoCajaAsync(e.CajaId))?.Id);
        Assert.Null(await Turnos.ObtenerTurnoAbiertoCajaAsync(otraCaja.Id));
        Assert.Null(await Turnos.ObtenerTurnoAbiertoEmpleadoAsync(e.EmpleadoId + 100));
    }

    [Fact]
    public async Task Crear_aplica_las_mismas_reglas_de_unicidad_que_abrir()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var otraCaja = await NuevaCajaAsync("CAJA-02");
        var otroEmpleado = await NuevoEmpleadoAsync("Beto");

        CreateTurnoCajaRequest Request(int cajaId, int empleadoId) => new()
        {
            CajaId = cajaId, EmpleadoId = empleadoId, FechaHoraApertura = DateTime.UtcNow,
            MontoInicial = 5m, Estado = EstadoTurnoCaja.Abierto
        };

        await Assert.ThrowsAsync<ConflictException>(() => Turnos.CrearAsync(Request(e.CajaId, otroEmpleado.Id)));
        await Assert.ThrowsAsync<ConflictException>(() => Turnos.CrearAsync(Request(otraCaja.Id, e.EmpleadoId)));
        await Assert.ThrowsAsync<NotFoundException>(() => Turnos.CrearAsync(Request(999, otroEmpleado.Id)));
        await Assert.ThrowsAsync<NotFoundException>(() => Turnos.CrearAsync(Request(otraCaja.Id, 999)));

        var creado = await Turnos.CrearAsync(Request(otraCaja.Id, otroEmpleado.Id));
        Assert.Equal("CAJA-02", creado.Caja?.Codigo);
        Assert.Equal(EstadoTurnoCaja.Abierto, creado.Estado);
    }

    [Fact]
    public async Task Crear_o_actualizar_no_pueden_cerrar_un_turno_sin_arqueo()
    {
        var e = await EscenarioClinica.CrearAsync(_app, conTurnoAbierto: false);

        await Assert.ThrowsAsync<BusinessException>(() => Turnos.CrearAsync(new CreateTurnoCajaRequest
        {
            CajaId = e.CajaId, EmpleadoId = e.EmpleadoId, FechaHoraApertura = DateTime.UtcNow.AddHours(-8),
            FechaHoraCierre = DateTime.UtcNow, MontoInicial = 0m, Estado = EstadoTurnoCaja.Abierto
        }));
        await Assert.ThrowsAsync<BusinessException>(() => Turnos.CrearAsync(new CreateTurnoCajaRequest
        {
            CajaId = e.CajaId, EmpleadoId = e.EmpleadoId, FechaHoraApertura = DateTime.UtcNow,
            MontoInicial = 0m, Estado = EstadoTurnoCaja.Cerrado
        }));

        var turno = await Turnos.AbrirAsync(new AbrirTurnoCajaRequest { CajaId = e.CajaId, EmpleadoId = e.EmpleadoId });
        await Assert.ThrowsAsync<BusinessException>(() => Turnos.ActualizarAsync(turno.Id, new UpdateTurnoCajaRequest
        {
            CajaId = e.CajaId, EmpleadoId = e.EmpleadoId, FechaHoraApertura = DateTime.UtcNow,
            FechaHoraCierre = DateTime.UtcNow, MontoInicial = 0m, Estado = EstadoTurnoCaja.Abierto
        }));
        await Assert.ThrowsAsync<BusinessException>(() => Turnos.ActualizarAsync(turno.Id, new UpdateTurnoCajaRequest
        {
            CajaId = e.CajaId, EmpleadoId = e.EmpleadoId, FechaHoraApertura = DateTime.UtcNow,
            MontoInicial = 0m, Estado = EstadoTurnoCaja.Cerrado
        }));
        Assert.Equal(EstadoTurnoCaja.Abierto, (await Turnos.ObtenerAsync(turno.Id)).Estado);
    }

    [Fact]
    public async Task Un_turno_cerrado_no_se_puede_modificar()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await _app.Get<Clinica.Api.Modules.Cajas.ArqueoCaja.Services.IArqueoCajaService>().RegistrarAsync(
            await ArqueoExactoAsync(e));
        await Turnos.CerrarAsync(e.TurnoId!.Value, new CerrarTurnoCajaRequest());

        await Assert.ThrowsAsync<ConflictException>(() => Turnos.ActualizarAsync(e.TurnoId.Value,
            new UpdateTurnoCajaRequest
            {
                CajaId = e.CajaId, EmpleadoId = e.EmpleadoId, FechaHoraApertura = DateTime.UtcNow,
                MontoInicial = 1m, Estado = EstadoTurnoCaja.Cerrado
            }));
    }

    private async Task<Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos.RegistrarArqueoCajaRequest> ArqueoExactoAsync(
        EscenarioClinica e)
    {
        var resumen = await _app.Get<Clinica.Api.Modules.Cajas.ArqueoCaja.Services.IArqueoCajaService>()
            .ObtenerResumenAsync(e.TurnoId!.Value);
        return new Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos.RegistrarArqueoCajaRequest
        {
            TurnoCajaId = e.TurnoId.Value,
            Detalles = resumen.Detalles.Select(d => new Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos.ArqueoCajaDetalleRequest
                { MetodoPagoId = d.MetodoPagoId, MonedaId = d.MonedaId, MontoContado = d.MontoEsperado }).ToList()
        };
    }

    [Fact]
    public async Task Un_empleado_no_puede_quedar_con_dos_turnos_abiertos_al_actualizar()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var otraCaja = await NuevaCajaAsync("CAJA-02");
        var beto = await NuevoEmpleadoAsync("Beto");
        var turnoBeto = await Turnos.AbrirAsync(new AbrirTurnoCajaRequest { CajaId = otraCaja.Id, EmpleadoId = beto.Id });

        await Assert.ThrowsAsync<ConflictException>(() => Turnos.ActualizarAsync(turnoBeto.Id,
            new UpdateTurnoCajaRequest
            {
                CajaId = otraCaja.Id, EmpleadoId = e.EmpleadoId, FechaHoraApertura = DateTime.UtcNow,
                MontoInicial = 0m, Estado = EstadoTurnoCaja.Abierto
            }));
    }

    [Fact]
    public async Task Con_operaciones_registradas_no_se_cambia_caja_empleado_ni_monto_inicial_pero_si_la_observacion()
    {
        var e = await EscenarioClinica.CrearAsync(_app, montoInicial: 10m);
        _app.Db.MovimientosCaja.Add(new Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.MovimientoCaja
            { TurnoCajaId = e.TurnoId!.Value, FechaHora = DateTime.UtcNow });
        await _app.Db.SaveChangesAsync();

        UpdateTurnoCajaRequest Edicion(decimal monto, string obs) => new()
        {
            CajaId = e.CajaId, EmpleadoId = e.EmpleadoId, FechaHoraApertura = DateTime.UtcNow,
            MontoInicial = monto, ObservacionApertura = obs, Estado = EstadoTurnoCaja.Abierto
        };

        await Assert.ThrowsAsync<ConflictException>(() => Turnos.ActualizarAsync(e.TurnoId.Value, Edicion(99m, "x")));
        var ok = await Turnos.ActualizarAsync(e.TurnoId.Value, Edicion(10m, "Corregida"));
        Assert.Equal("Corregida", ok.ObservacionApertura);
    }

    [Fact]
    public async Task No_se_elimina_un_turno_con_operaciones_registradas()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        _app.Db.MovimientosCaja.Add(new Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.MovimientoCaja
            { TurnoCajaId = e.TurnoId!.Value, FechaHora = DateTime.UtcNow });
        await _app.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<ConflictException>(() => Turnos.EliminarAsync(e.TurnoId.Value));
        Assert.Single(await _app.Db.TurnosCaja.ToListAsync());
    }

    [Fact]
    public async Task Actualizar_cambia_datos_y_no_permite_chocar_con_otro_turno_abierto()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var otraCaja = await NuevaCajaAsync("CAJA-02");
        var beto = await NuevoEmpleadoAsync("Beto");
        var otro = await Turnos.AbrirAsync(new AbrirTurnoCajaRequest
            { CajaId = otraCaja.Id, EmpleadoId = beto.Id, MontoInicial = 1m });

        UpdateTurnoCajaRequest Edicion(int cajaId, decimal monto) => new()
        {
            CajaId = cajaId, EmpleadoId = beto.Id, FechaHoraApertura = DateTime.UtcNow, MontoInicial = monto,
            ObservacionApertura = "Editado", Estado = EstadoTurnoCaja.Abierto
        };

        await Assert.ThrowsAsync<ConflictException>(() => Turnos.ActualizarAsync(otro.Id, Edicion(e.CajaId, 2m)));
        var actualizado = await Turnos.ActualizarAsync(otro.Id, Edicion(otraCaja.Id, 9m));

        Assert.Equal(9m, actualizado.MontoInicial);
        Assert.Equal("Editado", actualizado.ObservacionApertura);
        await Assert.ThrowsAsync<NotFoundException>(() => Turnos.ActualizarAsync(999, Edicion(otraCaja.Id, 1m)));
    }

    [Fact]
    public async Task Eliminar_borra_el_turno_y_falla_si_no_existe()
    {
        var e = await EscenarioClinica.CrearAsync(_app);

        await Turnos.EliminarAsync(e.TurnoId!.Value);

        Assert.Empty(await _app.Db.TurnosCaja.ToListAsync());
        await Assert.ThrowsAsync<NotFoundException>(() => Turnos.EliminarAsync(e.TurnoId.Value));
    }
}
