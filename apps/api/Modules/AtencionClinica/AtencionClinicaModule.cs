using Clinica.Api.Modules.AtencionClinica.CargosInsumo.Endpoints;
using Clinica.Api.Modules.AtencionClinica.CargosInsumo.Services;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Endpoints;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Services;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Endpoints;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Services;

namespace Clinica.Api.Modules.AtencionClinica;

public static class AtencionClinicaModule
{
    public static IServiceCollection AddAtencionClinicaModule(this IServiceCollection services)
    {
        services.AddScoped<IInternacionService, InternacionService>();
        services.AddScoped<IEmergenciaService, EmergenciaService>();
        services.AddScoped<ICargoInsumoService, CargoInsumoService>();
        return services;
    }

    public static IEndpointRouteBuilder MapAtencionClinicaModule(this IEndpointRouteBuilder app)
    {
        app.MapInternacionEndpoints();
        app.MapEmergenciaEndpoints();
        app.MapCargoInsumoEndpoints();
        return app;
    }
}
