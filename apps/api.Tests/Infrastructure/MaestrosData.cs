using Clinica.Api.Data;
using Clinica.Api.Data.Seed;

namespace Clinica.Api.Tests.Infrastructure;

/// <summary>
/// Datos maestros que el sistema espera encontrar, sembrados con los seeds reales
/// (moneda base, métodos de pago, conceptos de caja, tipos de movimiento, servicio y paciente de farmacia).
/// </summary>
public static class MaestrosData
{
    public static async Task SembrarAsync(TestApp app)
    {
        var services = app.Services;

        await MonedaSeed.SeedAsync(services);
        await MetodoPagoSeed.SeedAsync(services);
        await TipoMovimientoCajaSeed.SeedAsync(services);
        await TipoMovimientoInventarioSeed.SeedAsync(services);
        await FarmaciaMostradorSeed.SeedAsync(services);

        app.Db.ChangeTracker.Clear();
    }
}
