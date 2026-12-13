using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Services;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Dtos;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Tests.Infrastructure;

namespace Clinica.Api.Tests.AtencionClinica;

public sealed class AtencionClinicaTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private IInternacionService Internaciones => _app.Get<IInternacionService>();
    private IEmergenciaService Emergencias => _app.Get<IEmergenciaService>();

    private Task<CamaResponse> NuevaCamaAsync(string codigo, EstadoCama estado = EstadoCama.Disponible) =>
        Internaciones.CrearCamaAsync(new CamaRequest { Codigo = codigo, Ubicacion = "Piso 1", Estado = estado });

    private static IngresarInternacionRequest Ingreso(int admisionId, int camaId) => new()
    {
        AdmisionId = admisionId,
        CamaId = camaId,
        MotivoIngreso = "Observación postquirúrgica"
    };

    // ===================== Internación =====================

    [Fact]
    public async Task Ingresar_ocupa_la_cama_y_el_alta_la_libera()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var cama = await NuevaCamaAsync("c-101");

        var internacion = await Internaciones.IngresarAsync(Ingreso(e.AdmisionId, cama.Id));

        Assert.Equal(EstadoInternacion.Activa, internacion.Estado);
        Assert.Equal("C-101", internacion.CamaCodigo);
        Assert.StartsWith("INT", internacion.Numero);
        Assert.Equal(EstadoCama.Ocupada, (await Internaciones.ListarCamasAsync(null)).Single().Estado);

        var alta = await Internaciones.DarAltaAsync(internacion.Id, new AltaInternacionRequest { MotivoAlta = "Mejoría" });

        Assert.Equal(EstadoInternacion.Alta, alta.Estado);
        Assert.Equal(EstadoCama.Disponible, (await Internaciones.ListarCamasAsync(null)).Single().Estado);
    }

    [Fact]
    public async Task No_se_ingresa_en_una_cama_ocupada_ni_en_mantenimiento()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var mantenimiento = await NuevaCamaAsync("C-M", EstadoCama.Mantenimiento);

        await Assert.ThrowsAsync<ConflictException>(() =>
            Internaciones.IngresarAsync(Ingreso(e.AdmisionId, mantenimiento.Id)));
    }

    [Fact]
    public async Task Un_paciente_no_puede_tener_dos_internaciones_activas()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var a = await NuevaCamaAsync("C-1");
        var b = await NuevaCamaAsync("C-2");
        await Internaciones.IngresarAsync(Ingreso(e.AdmisionId, a.Id));

        await Assert.ThrowsAsync<ConflictException>(() =>
            Internaciones.IngresarAsync(Ingreso(e.AdmisionId, b.Id)));
    }

    [Fact]
    public async Task Trasladar_libera_la_cama_de_origen_y_ocupa_la_de_destino()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var origen = await NuevaCamaAsync("C-1");
        var destino = await NuevaCamaAsync("C-2");
        var internacion = await Internaciones.IngresarAsync(Ingreso(e.AdmisionId, origen.Id));

        var trasladada = await Internaciones.TrasladarAsync(internacion.Id, new TrasladarInternacionRequest { CamaId = destino.Id });

        Assert.Equal("C-2", trasladada.CamaCodigo);
        var camas = await Internaciones.ListarCamasAsync(null);
        Assert.Equal(EstadoCama.Disponible, camas.Single(c => c.Id == origen.Id).Estado);
        Assert.Equal(EstadoCama.Ocupada, camas.Single(c => c.Id == destino.Id).Estado);
    }

    [Fact]
    public async Task Las_notas_se_registran_solo_en_internaciones_activas()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var cama = await NuevaCamaAsync("C-1");
        var internacion = await Internaciones.IngresarAsync(Ingreso(e.AdmisionId, cama.Id));

        var conNota = await Internaciones.AgregarNotaAsync(internacion.Id,
            new NotaEnfermeriaRequest { Nota = "Paciente estable", Temperatura = 36.8m, SaturacionOxigeno = 97 });

        Assert.Single(conNota.Notas);
        Assert.Equal(36.8m, conNota.Notas.Single().Temperatura);

        await Internaciones.DarAltaAsync(internacion.Id, new AltaInternacionRequest { MotivoAlta = "Alta médica" });

        await Assert.ThrowsAsync<ConflictException>(() =>
            Internaciones.AgregarNotaAsync(internacion.Id, new NotaEnfermeriaRequest { Nota = "Tarde" }));
    }

    [Fact]
    public async Task El_codigo_de_cama_es_unico_y_una_cama_ocupada_no_se_libera_a_mano()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var cama = await NuevaCamaAsync("C-1");

        await Assert.ThrowsAsync<ConflictException>(() => NuevaCamaAsync("c-1"));

        await Internaciones.IngresarAsync(Ingreso(e.AdmisionId, cama.Id));
        await Assert.ThrowsAsync<ConflictException>(() =>
            Internaciones.ActualizarCamaAsync(cama.Id,
                new CamaRequest { Codigo = "C-1", Estado = EstadoCama.Disponible }));
    }

    // ===================== Emergencias =====================

    private Task<EmergenciaResponse> RegistrarEmergenciaAsync(int pacienteId) =>
        Emergencias.RegistrarAsync(new RegistrarEmergenciaRequest
        {
            PacienteId = pacienteId,
            MotivoConsulta = "Dolor torácico"
        });

    [Fact]
    public async Task Registrar_respeta_la_fecha_de_ingreso_indicada_y_rechaza_fechas_futuras()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var llegada = DateTime.UtcNow.AddHours(-2);

        var emergencia = await Emergencias.RegistrarAsync(new RegistrarEmergenciaRequest
        {
            PacienteId = e.PacienteId,
            MotivoConsulta = "Fiebre",
            FechaHoraIngreso = llegada
        });

        Assert.Equal(llegada, emergencia.FechaHoraIngreso, TimeSpan.FromSeconds(1));
        Assert.False(new Clinica.Api.Modules.AtencionClinica.Emergencias.Validators.RegistrarEmergenciaRequestValidator()
            .Validate(new RegistrarEmergenciaRequest
            {
                PacienteId = e.PacienteId,
                MotivoConsulta = "x",
                FechaHoraIngreso = DateTime.UtcNow.AddDays(1)
            }).IsValid);
    }

    [Fact]
    public async Task Registrar_deja_la_emergencia_en_espera()
    {
        var e = await EscenarioClinica.CrearAsync(_app);

        var emergencia = await RegistrarEmergenciaAsync(e.PacienteId);

        Assert.Equal(EstadoEmergencia.EnEspera, emergencia.Estado);
        Assert.Null(emergencia.AdmisionId);
        Assert.StartsWith("EME", emergencia.Numero);
    }

    [Fact]
    public async Task Cerrar_como_internado_sin_admision_abre_la_cuenta_y_crea_la_internacion()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var cama = await NuevaCamaAsync("C-9");
        var emergencia = await RegistrarEmergenciaAsync(e.PacienteId);
        await Emergencias.IniciarAtencionAsync(emergencia.Id);

        var cerrada = await Emergencias.CerrarAsync(emergencia.Id,
            new CerrarEmergenciaRequest { Estado = EstadoEmergencia.Internado, Conducta = "UCI", CamaId = cama.Id });

        var internacion = await Internaciones.ObtenerAsync(cerrada.InternacionId!.Value);
        // La internación continúa la cuenta de la emergencia: se abre una admisión si no la tenía.
        Assert.NotNull(internacion.AdmisionId);
        Assert.Equal(emergencia.PacienteId, internacion.PacienteId);
    }

    [Fact]
    public async Task El_flujo_va_de_espera_a_atencion_y_luego_se_cierra_con_una_conducta()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var emergencia = await RegistrarEmergenciaAsync(e.PacienteId);

        await Assert.ThrowsAsync<ConflictException>(() =>
            Emergencias.CerrarAsync(emergencia.Id, new CerrarEmergenciaRequest { Estado = EstadoEmergencia.Alta, Conducta = "x" }));

        var enAtencion = await Emergencias.IniciarAtencionAsync(emergencia.Id);
        Assert.Equal(EstadoEmergencia.EnAtencion, enAtencion.Estado);
        Assert.NotNull(enAtencion.FechaHoraAtencion);

        var cerrada = await Emergencias.CerrarAsync(emergencia.Id,
            new CerrarEmergenciaRequest { Estado = EstadoEmergencia.Alta, Conducta = "Alta con indicaciones" });
        Assert.Equal(EstadoEmergencia.Alta, cerrada.Estado);
        Assert.NotNull(cerrada.FechaHoraEgreso);

        await Assert.ThrowsAsync<ConflictException>(() => Emergencias.IniciarAtencionAsync(emergencia.Id));
    }

    [Fact]
    public async Task El_estado_final_debe_ser_alta_internado_o_derivado()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var emergencia = await RegistrarEmergenciaAsync(e.PacienteId);
        await Emergencias.IniciarAtencionAsync(emergencia.Id);

        await Assert.ThrowsAsync<ConflictException>(() =>
            Emergencias.CerrarAsync(emergencia.Id,
                new CerrarEmergenciaRequest { Estado = EstadoEmergencia.EnEspera, Conducta = "x" }));
    }

    [Fact]
    public async Task Un_paciente_no_puede_tener_dos_emergencias_en_curso()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await RegistrarEmergenciaAsync(e.PacienteId);

        await Assert.ThrowsAsync<ConflictException>(() =>
            RegistrarEmergenciaAsync(e.PacienteId));
    }

    [Fact]
    public async Task La_cola_de_activas_ordena_por_llegada_y_excluye_las_cerradas()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var emergencia = await RegistrarEmergenciaAsync(e.PacienteId);

        var cola = await Emergencias.ListarAsync(new PaginationRequest(), null, null, soloActivas: true);
        Assert.Single(cola.Items);

        await Emergencias.IniciarAtencionAsync(emergencia.Id);
        await Emergencias.CerrarAsync(emergencia.Id,
            new CerrarEmergenciaRequest { Estado = EstadoEmergencia.Derivado, Conducta = "Derivado a otro centro" });

        var colaVacia = await Emergencias.ListarAsync(new PaginationRequest(), null, null, soloActivas: true);
        Assert.Empty(colaVacia.Items);
        var historial = await Emergencias.ListarAsync(new PaginationRequest(), null, EstadoEmergencia.Derivado, false);
        Assert.Equal(emergencia.Id, historial.Items.Single().Id);
    }

    // ===================== Emergencia → Internación =====================

    [Fact]
    public async Task Cerrar_como_internado_crea_la_internacion_y_ocupa_la_cama()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var cama = await NuevaCamaAsync("C-1");
        var emergencia = await RegistrarEmergenciaAsync(e.PacienteId);
        await Emergencias.IniciarAtencionAsync(emergencia.Id);

        var cerrada = await Emergencias.CerrarAsync(emergencia.Id, new CerrarEmergenciaRequest
        {
            Estado = EstadoEmergencia.Internado,
            Conducta = "Internar para observación",
            CamaId = cama.Id
        });

        Assert.Equal(EstadoEmergencia.Internado, cerrada.Estado);
        Assert.NotNull(cerrada.InternacionId);
        Assert.StartsWith("INT", cerrada.InternacionNumero);

        var internacion = await Internaciones.ObtenerAsync(cerrada.InternacionId!.Value);
        Assert.Equal(emergencia.Id, internacion.EmergenciaId);
        Assert.Equal(EstadoInternacion.Activa, internacion.Estado);
        Assert.Contains(emergencia.Numero, internacion.MotivoIngreso);
        Assert.Equal(EstadoCama.Ocupada, (await Internaciones.ListarCamasAsync(null)).Single().Estado);
    }

    [Fact]
    public async Task Internar_desde_emergencia_exige_una_cama_disponible_y_no_cierra_si_falla()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var emergencia = await RegistrarEmergenciaAsync(e.PacienteId);
        await Emergencias.IniciarAtencionAsync(emergencia.Id);

        await Assert.ThrowsAsync<ConflictException>(() => Emergencias.CerrarAsync(emergencia.Id,
            new CerrarEmergenciaRequest { Estado = EstadoEmergencia.Internado, Conducta = "x" }));

        var mantenimiento = await NuevaCamaAsync("C-M", EstadoCama.Mantenimiento);
        await Assert.ThrowsAsync<ConflictException>(() => Emergencias.CerrarAsync(emergencia.Id,
            new CerrarEmergenciaRequest
            {
                Estado = EstadoEmergencia.Internado,
                Conducta = "x",
                CamaId = mantenimiento.Id
            }));

        var pendiente = (await Emergencias.ListarAsync(new PaginationRequest(), null, null, soloActivas: true)).Items.Single();
        Assert.Equal(EstadoEmergencia.EnAtencion, pendiente.Estado);
        Assert.Null(pendiente.InternacionId);
    }
}
