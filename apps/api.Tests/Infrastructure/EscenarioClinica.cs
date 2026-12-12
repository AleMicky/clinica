using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.Caja.Entity;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Recepcion.Admision.Entity;
using Clinica.Api.Modules.Recepcion.Admision.Enums;
using Clinica.Api.Modules.Recepcion.Pacientes.Entity;
using Clinica.Api.Modules.RecursosHumanos.Empleado.Entity;
using Clinica.Api.Modules.Seguridad.Personas.Entity;
using Clinica.Api.Modules.Seguridad.Usuarios.Entity;
using Clinica.Api.Modules.Servicios.CategoriaServicio.Entity;
using Clinica.Api.Modules.Servicios.Servicios.Entity;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Infrastructure;

/// <summary>
/// Datos mínimos de una clínica en funcionamiento: maestros sembrados, una caja con su cajero, un paciente con
/// admisión confirmada y un servicio facturable. Sirve de base para probar ventas, cobros, turnos y arqueos.
/// </summary>
public sealed record EscenarioClinica(
    int CajaId,
    int? TurnoId,
    int EmpleadoId,
    int PacienteId,
    int AdmisionId,
    int ServicioId,
    int MonedaId,
    int EfectivoId,
    int TarjetaId)
{
    public static async Task<EscenarioClinica> CrearAsync(
        TestApp app,
        decimal montoInicial = 0m,
        bool conTurnoAbierto = true)
    {
        await MaestrosData.SembrarAsync(app);
        var db = app.Db;

        var personaCajero = NuevaPersona("Ana", "Cajera", "1234567");
        var personaPaciente = NuevaPersona("Pedro", "Paciente", "7654321");
        db.Personas.AddRange(personaCajero, personaPaciente);
        await db.SaveChangesAsync();

        var empleado = new Empleado { PersonaId = personaCajero.Id };
        var caja = new Caja { Codigo = "CAJA-01", Nombre = "Caja principal" };
        var paciente = new Paciente { NumeroHistoriaClinica = "HC-0001", PersonaId = personaPaciente.Id };
        var categoria = new CategoriaServicio { Codigo = "CON", Nombre = "Consultas" };

        db.Users.Add(new Usuario
        {
            UserName = "ana",
            Email = "ana@clinica.local",
            PersonaId = personaCajero.Id,
            Activo = true
        });
        db.AddRange(empleado, caja, paciente, categoria);
        await db.SaveChangesAsync();

        var servicio = new Servicio { Codigo = "CON-GEN", Nombre = "Consulta general", CategoriaServicioId = categoria.Id };
        var admision = new Admision
        {
            Numero = "ADM-000001",
            PacienteId = paciente.Id,
            RecepcionistaId = empleado.Id,
            FechaHora = DateTime.UtcNow,
            Estado = EstadoAdmision.Confirmada
        };
        db.AddRange(servicio, admision);
        await db.SaveChangesAsync();

        int? turnoId = null;
        if (conTurnoAbierto)
        {
            var turno = new TurnoCaja
            {
                CajaId = caja.Id,
                EmpleadoId = empleado.Id,
                FechaHoraApertura = DateTime.UtcNow,
                MontoInicial = montoInicial,
                Estado = EstadoTurnoCaja.Abierto
            };
            db.TurnosCaja.Add(turno);
            await db.SaveChangesAsync();
            turnoId = turno.Id;
        }

        var moneda = await db.Monedas.SingleAsync(m => m.EsBase);
        var efectivo = await db.MetodosPago.SingleAsync(m => m.Codigo == "EFECTIVO");
        var tarjeta = await db.MetodosPago.FirstAsync(m => m.Codigo != "EFECTIVO");

        db.ChangeTracker.Clear();

        return new EscenarioClinica(
            caja.Id, turnoId, empleado.Id, paciente.Id, admision.Id, servicio.Id, moneda.Id, efectivo.Id, tarjeta.Id);
    }

    private static Persona NuevaPersona(string nombres, string apellido, string documento) => new()
    {
        Nombres = nombres,
        ApellidoPaterno = apellido,
        TipoDocumento = "CI",
        NumeroDocumento = documento
    };
}
