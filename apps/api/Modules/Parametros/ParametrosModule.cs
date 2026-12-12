using Clinica.Api.Modules.Parametros.Banco.Endpoints;
using Clinica.Api.Modules.Parametros.Banco.Services;
using Clinica.Api.Modules.Parametros.Catalogo.Endpoints;
using Clinica.Api.Modules.Parametros.Catalogo.Services;
using Clinica.Api.Modules.Parametros.Correlativo.Endpoints;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Modules.Parametros.MetodoPago.Endpoints;
using Clinica.Api.Modules.Parametros.MetodoPago.Services;
using Clinica.Api.Modules.Parametros.Moneda.Endpoints;
using Clinica.Api.Modules.Parametros.Moneda.Services;
using Clinica.Api.Modules.Parametros.UnidadesMedida.Endpoints;
using Clinica.Api.Modules.Parametros.UnidadesMedida.Services;

namespace Clinica.Api.Modules.Parametros;

public static class ParametrosModule
{
    public static IServiceCollection AddParametrosModule(
        this IServiceCollection services)
    {
        services.AddScoped<ICatalogoGrupoService, CatalogoGrupoService>();
        services.AddScoped<ICatalogoItemService, CatalogoItemService>();
        services.AddScoped<IUnidadesMedidaService, UnidadesMedidaService>();
        services.AddScoped<IUnidadesMedidaImportacionService, UnidadesMedidaImportacionService>();
        services.AddScoped<IMonedaService, MonedaService>();
        services.AddScoped<ITipoCambioService, TipoCambioService>();
        services.AddScoped<IMetodoPagoService, MetodoPagoService>();
        services.AddScoped<ICorrelativoService, CorrelativoService>();
        services.AddScoped<IBancoService, BancoService>();
        services.AddScoped<ICuentaBancariaService, CuentaBancariaService>();

        return services;
    }

    public static IEndpointRouteBuilder MapParametrosModule(this IEndpointRouteBuilder app)
    {
        app.MapCatalogoEndpoints();
        app.MapUnidadesMedidaEndpoints();
        app.MapMonedaEndpoints();
        app.MapTipoCambioEndpoints();
        app.MapMetodoPagoEndpoints();
        app.MapCorrelativoEndpoints();
        app.MapBancoEndpoints();

        return app;
    }
}