using Clinica.Api.Modules.Recepcion.Pacientes.Entity;
using Clinica.Api.Modules.Seguridad.Personas.Entity;
using Clinica.Api.Modules.Servicios.CategoriaServicio.Entity;
using Clinica.Api.Modules.Servicios.Servicios.Entity;
using Clinica.Api.Shared.Constants;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Data.Seed;

/// <summary>
/// Datos que Farmacia necesita para vender en mostrador: el servicio con el que se factura
/// la dispensación y el paciente genérico "Cliente Mostrador".
/// </summary>
public static class FarmaciaMostradorSeed
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await SeedServicioAsync(db);
        await SeedPacienteMostradorAsync(db);
    }

    private static async Task SeedServicioAsync(AppDbContext db)
    {
        var existe = await db.Servicio.AnyAsync(s =>
            s.Activo &&
            (s.Codigo == DatosMaestros.ServicioFarmaciaCodigo ||
             s.Codigo == DatosMaestros.ServicioFarmaciaLegadoCodigo));

        if (existe)
            return;

        var categoria = await db.CategoriaServicio
            .FirstOrDefaultAsync(c => c.Codigo == DatosMaestros.CategoriaServicioFarmaciaCodigo && c.Activo);

        if (categoria is null)
        {
            categoria = new CategoriaServicio
            {
                Codigo = DatosMaestros.CategoriaServicioFarmaciaCodigo,
                Nombre = "FARMACIA Y MEDICAMENTOS",
                Descripcion = "Dispensación y venta de medicamentos en farmacia",
                Activo = true
            };
            db.CategoriaServicio.Add(categoria);
            await db.SaveChangesAsync();
        }

        db.Servicio.Add(new Servicio
        {
            CategoriaServicioId = categoria.Id,
            Codigo = DatosMaestros.ServicioFarmaciaCodigo,
            Nombre = "Dispensación de Medicamentos (Farmacia)",
            Descripcion = "Cargo por dispensación de medicamentos e insumos farmacéuticos",
            Activo = true
        });
        await db.SaveChangesAsync();
    }

    private static async Task SeedPacienteMostradorAsync(AppDbContext db)
    {
        if (await db.Pacientes.AnyAsync(p =>
                p.NumeroHistoriaClinica == DatosMaestros.PacienteMostradorHistoriaClinica && p.Activo))
            return;

        var persona = await db.Personas.FirstOrDefaultAsync(p =>
            p.TipoDocumento == "CI" &&
            p.NumeroDocumento == DatosMaestros.PacienteMostradorDocumento &&
            p.ComplementoDocumento == null);

        if (persona is null)
        {
            persona = new Persona
            {
                Nombres = "Cliente Mostrador",
                ApellidoPaterno = "Farmacia",
                FechaNacimiento = new DateOnly(1990, 1, 1),
                TipoDocumento = "CI",
                NumeroDocumento = DatosMaestros.PacienteMostradorDocumento,
                Genero = "Otro",
                Activo = true
            };
            db.Personas.Add(persona);
            await db.SaveChangesAsync();
        }

        db.Pacientes.Add(new Paciente
        {
            PersonaId = persona.Id,
            NumeroHistoriaClinica = DatosMaestros.PacienteMostradorHistoriaClinica,
            Activo = true
        });
        await db.SaveChangesAsync();
    }
}
