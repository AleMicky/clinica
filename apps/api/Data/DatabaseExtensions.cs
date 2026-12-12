using Clinica.Api.Data.Seed;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Data;

public static class DatabaseExtensions
{
    public static IServiceCollection AddAppDatabase(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
                               ?? throw new InvalidOperationException(
                                   "No se encontró la cadena de conexión DefaultConnection.");

        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            options.UseSqlServer(connectionString);
            options.AddInterceptors(sp.GetRequiredService<Shared.Persistence.AuditSaveChangesInterceptor>());
        });

        return services;
    }

    /// <summary>
    /// Aplica migraciones al arrancar en Development, o en cualquier entorno
    /// si Database:MigrateOnStartup es true.
    /// </summary>
    public static async Task ApplyMigrationsAsync(this WebApplication app)
    {
        var enabled = app.Configuration.GetValue("Database:MigrateOnStartup", app.Environment.IsDevelopment());

        if (!enabled)
        {
            app.Logger.LogInformation(
                "Migraciones automáticas deshabilitadas (Database:MigrateOnStartup=false).");
            return;
        }

        using var scope = app.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync();
    }

    public static async Task RunSeedsAsync(this WebApplication app)
    {
        if (!app.Configuration.GetValue("RunSeeds", false))
            return;

        var services = app.Services;

        // El orden importa: hay seeds que dependen de datos de los anteriores.
        await IdentitySeed.SeedAsync(services);
        await CatalogoSeed.SeedAsync(services);
        await MonedaSeed.SeedAsync(services);
        await MetodoPagoSeed.SeedAsync(services);
        await BancoSeed.SeedAsync(services);
        await RecursosHumanosSeed.SeedAsync(services);
        await ServiciosSeed.SeedAsync(services);
        await TarifarioSeed.SeedAsync(services);
        await EspecialidadSeed.SeedAsync(services);
        await AlmacenSeed.SeedAsync(services);
        await MarcaSeed.SeedAsync(services);
        await UnidadesMedidaSeed.SeedAsync(services);
        await ProveedorSeed.SeedAsync(services);
        await TipoMovimientoInventarioSeed.SeedAsync(services);
        await TipoMovimientoCajaSeed.SeedAsync(services);
        await OpcionMenuSeed.SeedAsync(services);
        await RolOpcionMenuSeed.SeedAsync(services);
        await FarmaciaSeed.SeedAsync(services);
        await QuirofanoSeed.SeedAsync(services);
        await FarmaciaMostradorSeed.SeedAsync(services);
    }
}
