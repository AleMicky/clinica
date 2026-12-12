using Clinica.Api.Modules.Recepcion.Admision.Endpoints;
using Clinica.Api.Modules.Recepcion.Admision.Services;
using Clinica.Api.Modules.Recepcion.Pacientes.Endpoints;
using Clinica.Api.Modules.Recepcion.Pacientes.Services;

namespace Clinica.Api.Modules.Recepcion;

public static class RecepcionModule
{
    public static IServiceCollection AddRecepcionModule(
        this IServiceCollection services)
    {
        services.AddScoped<IPacienteService, PacienteService>();
        services.AddScoped<IPacienteConvenioService, PacienteConvenioService>();
        services.AddScoped<IAdmisionService, AdmisionService>();
        services.AddScoped<IAdmisionDetalleService, AdmisionDetalleService>();
        services.AddScoped<IAdmisionPdfService, AdmisionPdfService>();
        services.AddScoped<IPacienteImportacionService, PacienteImportacionService>();

        return services;
    }

    public static IEndpointRouteBuilder MapRecepcionModule(
        this IEndpointRouteBuilder app)
    {
        app.MapPacienteEndpoints();
        app.MapAdmisionEndpoints();

        return app;
    }
}