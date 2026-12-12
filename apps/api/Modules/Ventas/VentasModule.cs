using Clinica.Api.Modules.Ventas.Venta.Endpoints;
using Clinica.Api.Modules.Ventas.Venta.Services;

namespace Clinica.Api.Modules.Ventas;

public static class VentasModule
{
    public static IServiceCollection AddVentasModule(
        this IServiceCollection services)
    {
        services.AddScoped<IVentaService, VentaService>();
        services.AddScoped<IVentaReporteService, VentaReporteService>();
        services.AddScoped<IVentaDetalleService, VentaDetalleService>();
        services.AddScoped<IVentaPagadorService, VentaPagadorService>();

        return services;
    }

    public static IEndpointRouteBuilder MapVentasModule(
        this IEndpointRouteBuilder app)
    {
        app.MapVentaEndpoints();

        return app;
    }
}
