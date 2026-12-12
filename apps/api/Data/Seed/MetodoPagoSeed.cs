using Clinica.Api.Modules.Parametros.MetodoPago.Entity;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Data.Seed;

public static class MetodoPagoSeed
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var metodos = new[]
        {
            new { Codigo = "EFECTIVO", Nombre = "Efectivo", RequiereReferencia = false },
            new { Codigo = "TARJETA", Nombre = "Tarjeta", RequiereReferencia = true },
            new { Codigo = "QR", Nombre = "Pago QR", RequiereReferencia = true },
            new { Codigo = "TRANSFERENCIA", Nombre = "Transferencia bancaria", RequiereReferencia = true }
        };

        var existentes = await db.MetodosPago
            .Select(m => m.Codigo)
            .ToListAsync();

        foreach (var metodo in metodos.Where(m => !existentes.Contains(m.Codigo)))
        {
            db.MetodosPago.Add(new MetodoPago
            {
                Codigo = metodo.Codigo,
                Nombre = metodo.Nombre,
                RequiereReferencia = metodo.RequiereReferencia,
                Activo = true
            });
        }

        await db.SaveChangesAsync();
    }
}
