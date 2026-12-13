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
        services.AddScoped<IEmergenciaInsumoService, EmergenciaInsumoService>();
        services.AddScoped<IEmergenciaServicioService, EmergenciaServicioService>();
        services.AddScoped<IEmergenciaCuentaService, EmergenciaCuentaService>();
        services.AddScoped<EmergenciaAdmision>();
        return services;
    }

    public static IEndpointRouteBuilder MapAtencionClinicaModule(this IEndpointRouteBuilder app)
    {
        app.MapInternacionEndpoints();
        app.MapEmergenciaEndpoints();
        return app;
    }
}
