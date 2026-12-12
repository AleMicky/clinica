using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.Caja.Entity;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.RecursosHumanos.Empleado.Entity;
using Clinica.Api.Modules.Seguridad.Personas.Entity;
using Clinica.Api.Modules.Seguridad.Usuarios.Entity;

namespace Clinica.Api.Tests.Infrastructure;

/// <summary>Una caja con un turno abierto atendido por un empleado con usuario.</summary>
public sealed record CajaData(int CajaId, int TurnoId, int EmpleadoId)
{
    public static async Task<CajaData> CrearTurnoAbiertoAsync(AppDbContext db)
    {
        var persona = new Persona
        {
            Nombres = "Ana",
            ApellidoPaterno = "Cajera",
            TipoDocumento = "CI",
            NumeroDocumento = "1234567"
        };
        db.Personas.Add(persona);
        await db.SaveChangesAsync();

        var empleado = new Empleado { PersonaId = persona.Id };
        var caja = new Caja { Codigo = "CAJA-01", Nombre = "Caja principal" };
        db.Users.Add(new Usuario
        {
            UserName = "ana",
            Email = "ana@clinica.local",
            PersonaId = persona.Id,
            Activo = true
        });
        db.AddRange(empleado, caja);
        await db.SaveChangesAsync();

        var turno = new TurnoCaja
        {
            CajaId = caja.Id,
            EmpleadoId = empleado.Id,
            FechaHoraApertura = DateTime.UtcNow,
            MontoInicial = 0m,
            Estado = EstadoTurnoCaja.Abierto
        };
        db.TurnosCaja.Add(turno);
        await db.SaveChangesAsync();

        return new CajaData(caja.Id, turno.Id, empleado.Id);
    }
}
