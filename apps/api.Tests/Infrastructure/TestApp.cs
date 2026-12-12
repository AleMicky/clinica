using Clinica.Api.Data;
using Clinica.Api.Modules;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Configuration;
using Clinica.Api.Shared.Extensions;
using Clinica.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Clinica.Api.Tests.Infrastructure;

/// <summary>
/// Contenedor de servicios real de la API (AddShared + AddModules) sobre una base de datos
/// en memoria aislada por prueba. Los servicios se resuelven directamente, sin HTTP.
/// </summary>
public sealed class TestApp : IDisposable
{
    private readonly ServiceProvider _root;
    private readonly IServiceScope _scope;

    public FakeCurrentUser User { get; } = new();

    public TestApp()
    {
        var databaseName = Guid.NewGuid().ToString();
        var services = new ServiceCollection();

        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Warning));
        services.AddOptions();
        services.Configure<ClinicaOptions>(_ => { });

        services.AddShared();

        services.RemoveAll<ICurrentUserService>();
        services.AddSingleton<ICurrentUserService>(User);

        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            options.UseInMemoryDatabase(databaseName);
            options.AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>());
            // InMemory no soporta transacciones: se ignora el aviso.
            options.ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning));
        });

        services.AddAuthentication();
        services.AddAppIdentity();
        services.AddModules();

        services.RemoveAll<ICorrelativoService>();
        services.AddSingleton<ICorrelativoService, FakeCorrelativoService>();

        _root = services.BuildServiceProvider();
        _scope = _root.CreateScope();
    }

    public IServiceProvider Services => _root;

    public AppDbContext Db => Get<AppDbContext>();

    public T Get<T>() where T : notnull =>
        _scope.ServiceProvider.GetRequiredService<T>();

    /// <summary>Crea un scope nuevo, con su propio DbContext (útil para releer datos sin caché).</summary>
    public IServiceScope NewScope() => _root.CreateScope();

    public void Dispose()
    {
        _scope.Dispose();
        _root.Dispose();
    }
}
