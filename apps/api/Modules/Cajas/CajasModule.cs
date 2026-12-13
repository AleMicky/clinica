using Clinica.Api.Modules.Cajas.CobroMostrador.Services;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Endpoints;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Services;
using Clinica.Api.Modules.Cajas.Caja.Endpoints;
using Clinica.Api.Modules.Cajas.Caja.Services;
using Clinica.Api.Modules.Cajas.Cobro.Endpoints;
using Clinica.Api.Modules.Cajas.Cobro.Services;
using Clinica.Api.Modules.Cajas.DevolucionCobro.Endpoints;
using Clinica.Api.Modules.Cajas.DevolucionCobro.Services;
using Clinica.Api.Modules.Cajas.Liquidacion.Endpoints;
using Clinica.Api.Modules.Cajas.Liquidacion.Services;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Endpoints;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Services;
using Clinica.Api.Modules.Cajas.TurnoCaja.Endpoints;
using Clinica.Api.Modules.Cajas.TurnoCaja.Services;

namespace Clinica.Api.Modules.Cajas;

public static class CajasModule
{
    public static IServiceCollection AddCajasModule(
        this IServiceCollection services)
    {
        services.AddScoped<ICajaService, CajaService>();
        services.AddScoped<ITurnoCajaService, TurnoCajaService>();
        services.AddScoped<TurnoCajaConsulta>();
        services.AddScoped<TurnoCajaResumenCierre>();
        services.AddScoped<TurnoCajaValidacion>();
        services.AddScoped<IMovimientoCajaService, MovimientoCajaService>();
        services.AddScoped<IMovimientoCajaCatalogoService, MovimientoCajaCatalogoService>();
        services.AddScoped<MovimientoCajaConsulta>();
        services.AddScoped<IMovimientoCajaReporteService, MovimientoCajaReporteService>();
        services.AddScoped<ICobroService, CobroService>();
        services.AddScoped<CobroEfectos>();
        services.AddScoped<CobroConsulta>();
        services.AddScoped<ICobroReporteService, CobroReporteService>();
        services.AddScoped<ICobroMostradorService, CobroMostradorService>();
        services.AddScoped<ICobroDetalleService, CobroDetalleService>();
        services.AddScoped<IDevolucionCobroService, DevolucionCobroService>();
        services.AddScoped<IArqueoCajaService, ArqueoCajaService>();
        services.AddScoped<ArqueoCajaConsulta>();
        services.AddScoped<ArqueoCajaResumen>();
        services.AddScoped<ArqueoCajaValidacion>();
        services.AddScoped<ILiquidacionService, LiquidacionService>();

        return services;
    }

    public static IEndpointRouteBuilder MapCajasModule(
        this IEndpointRouteBuilder app)
    {
        app.MapCajaEndpoints();
        app.MapTurnoCajaEndpoints();
        app.MapMovimientoCajaEndpoints();
        app.MapTipoMovimientoCajaEndpoints();
        app.MapConceptoMovimientoCajaEndpoints();
        app.MapCobroEndpoints();
        app.MapDevolucionCobroEndpoints();
        app.MapArqueoCajaEndpoints();
        app.MapLiquidacionEndpoints();

        return app;
    }
}