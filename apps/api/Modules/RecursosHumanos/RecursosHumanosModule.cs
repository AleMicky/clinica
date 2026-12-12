using Clinica.Api.Modules.RecursosHumanos.AsignacionEmpleado.Endpoints;
using Clinica.Api.Modules.RecursosHumanos.AsignacionEmpleado.Services;
using Clinica.Api.Modules.RecursosHumanos.Area.Endpoints;
using Clinica.Api.Modules.RecursosHumanos.Area.Services;
using Clinica.Api.Modules.RecursosHumanos.Cargo.Endpoints;
using Clinica.Api.Modules.RecursosHumanos.Cargo.Services;
using Clinica.Api.Modules.RecursosHumanos.Empleado.Endpoints;
using Clinica.Api.Modules.RecursosHumanos.Empleado.Services;
using Clinica.Api.Modules.RecursosHumanos.Especialidad.Endpoints;
using Clinica.Api.Modules.RecursosHumanos.Especialidad.Services;
using Clinica.Api.Modules.RecursosHumanos.Medico.Endpoints;
using Clinica.Api.Modules.RecursosHumanos.Medico.Services;
using MedicoEspecialidadEndpoints =
    Clinica.Api.Modules.RecursosHumanos.Medico.Endpoints.MedicoEspecialidadEndpoints;
using MedicoEspecialidadService =
    Clinica.Api.Modules.RecursosHumanos.Medico.Services.MedicoEspecialidadService;
using MedicoServicioAcuerdoEndpoints =
    Clinica.Api.Modules.RecursosHumanos.Medico.Endpoints.MedicoServicioAcuerdoEndpoints;
using MedicoServicioAcuerdoService =
    Clinica.Api.Modules.RecursosHumanos.Medico.Services.MedicoServicioAcuerdoService;
using Clinica.Api.Modules.RecursosHumanos.TipoArea.Endpoints;
using Clinica.Api.Modules.RecursosHumanos.TipoArea.Services;

namespace Clinica.Api.Modules.RecursosHumanos;

public static class RecursosHumanosModule
{
    public static IServiceCollection AddRecursosHumanosModule(this IServiceCollection services)
    {
        services.AddScoped<ITipoAreaService, TipoAreaService>();
        services.AddScoped<IAreaService, AreaService>();
        services.AddScoped<IAreaImportacionService, AreaImportacionService>();
        services.AddScoped<ICargoService, CargoService>();
        services.AddScoped<ICargoImportacionService, CargoImportacionService>();
        services.AddScoped<IEmpleadoService, EmpleadoService>();
        services.AddScoped<IEmpleadoImportacionService, EmpleadoImportacionService>();
        services.AddScoped<IAsignacionEmpleadoService, AsignacionEmpleadoService>();
        services.AddScoped<IEspecialidadService, EspecialidadService>();
        services.AddScoped<IEspecialidadImportacionService, EspecialidadImportacionService>();
        services.AddScoped<IMedicoService, MedicoService>();
        services.AddScoped<IMedicoImportacionService, MedicoImportacionService>();
        services.AddScoped<IMedicoEspecialidadService, MedicoEspecialidadService>();
        services.AddScoped<IMedicoServicioAcuerdoService, MedicoServicioAcuerdoService>();

        return services;
    }

    public static IEndpointRouteBuilder MapRecursosHumanosModule(this IEndpointRouteBuilder app)
    {
        app.MapTipoAreaEndpoints();
        app.MapAreaEndpoints();
        app.MapCargoEndpoints();
        app.MapEmpleadoEndpoints();
        app.MapAsignacionEmpleadoEndpoints();
        app.MapEspecialidadEndpoints();
        app.MapMedicoEndpoints();
        app.MapMedicoEspecialidadEndpoints();
        app.MapMedicoServicioAcuerdoEndpoints();

        return app;
    }
}