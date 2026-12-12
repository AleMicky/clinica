using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Services;
using Clinica.Api.Shared.Authorization;
using Clinica.Api.Shared.Constants;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Shared.Validation;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Endpoints;

public static class EmergenciaEndpoints
{
    public static IEndpointRouteBuilder MapEmergenciaEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/emergencias")
            .WithTags("Emergencias")
            .RequireAuthorization()
            .RequireMenuAccess([MenuCodes.Emergencias]);

        group.MapGet("/", async (
                [AsParameters] PaginationRequest pagination,
                string? search,
                string? estado,
                bool? soloActivas,
                IEmergenciaService service,
                CancellationToken ct) =>
                Results.Ok(await service.ListarAsync(
                    pagination, search, EnumQuery.Parse<EstadoEmergencia>(estado), soloActivas ?? false, ct)))
            .WithName("ListarEmergencias");

        group.MapGet("/{id:int}", async (int id, IEmergenciaService service, CancellationToken ct) =>
            Results.Ok(await service.ObtenerAsync(id, ct)))
            .WithName("ObtenerEmergencia");

        group.MapPost("/", async (RegistrarEmergenciaRequest request, IEmergenciaService service, CancellationToken ct) =>
            {
                var result = await service.RegistrarAsync(request, ct);
                return Results.Created($"{ApiRoutes.Prefix}/emergencias/{result.Id}", result);
            })
            .WithName("RegistrarEmergencia")
            .Validate<RegistrarEmergenciaRequest>();

        group.MapPut("/{id:int}/triaje", async (
                int id, ActualizarTriajeRequest request, IEmergenciaService service, CancellationToken ct) =>
                Results.Ok(await service.ActualizarTriajeAsync(id, request, ct)))
            .WithName("ActualizarTriajeEmergencia")
            .Validate<ActualizarTriajeRequest>();

        group.MapPost("/{id:int}/iniciar-atencion", async (int id, IEmergenciaService service, CancellationToken ct) =>
            Results.Ok(await service.IniciarAtencionAsync(id, ct)))
            .WithName("IniciarAtencionEmergencia");

        group.MapPost("/{id:int}/cerrar", async (
                int id, CerrarEmergenciaRequest request, IEmergenciaService service, CancellationToken ct) =>
                Results.Ok(await service.CerrarAsync(id, request, ct)))
            .WithName("CerrarEmergencia")
            .Validate<CerrarEmergenciaRequest>();

        return app;
    }
}
