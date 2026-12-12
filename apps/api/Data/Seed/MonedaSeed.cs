using Clinica.Api.Modules.Parametros.Moneda.Entity;
using Clinica.Api.Shared.Constants;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Data.Seed;

public static class MonedaSeed
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (await db.Monedas.AnyAsync(m => m.EsBase && m.Activo))
            return;

        var bob = await db.Monedas.FirstOrDefaultAsync(m => m.Codigo == DatosMaestros.MonedaBaseCodigo);

        if (bob is null)
        {
            db.Monedas.Add(new Moneda
            {
                Codigo = DatosMaestros.MonedaBaseCodigo,
                Nombre = "Boliviano",
                Simbolo = "Bs.",
                Decimales = 2,
                EsBase = true,
                Activo = true
            });
        }
        else
        {
            bob.EsBase = true;
            bob.Activo = true;
        }

        await db.SaveChangesAsync();
    }
}
