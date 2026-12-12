using Clinica.Api.Modules.AtencionClinica.Internaciones.Dtos;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Services;
using Clinica.Api.Shared.Authorization;
using Clinica.Api.Shared.Constants;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Shared.Validation;

namespace Clinica.Api.Modules.AtencionClinica.Internaciones.Endpoints;

public static class InternacionEndpoints
{
    public static IEndpointRouteBuilder MapInternacionEndpoints(this IEndpointRouteBuilder app)
    {
        var camas = app.MapGroup("/camas")
            .WithTags("Camas")
            .RequireAuthorization()
            // Gestionar camas exige CAMAS; consultarlas también lo necesitan las pantallas que asignan camas.
            .RequireMenuAccess([MenuCodes.Camas], [MenuCodes.Camas, MenuCodes.Internacion, MenuCodes.Emergencias]);

        camas.MapGet("/", async (string? estado, IInternacionService service, CancellationToken ct) =>
            Results.Ok(await service.ListarCamasAsync(EnumQuery.Parse<EstadoCama>(estado), ct)))
            .WithName("ListarCamas");

        camas.MapPost("/", async (CamaRequest request, IInternacionService service, CancellationToken ct) =>
            {
                var result = await service.CrearCamaAsync(request, ct);
                return Results.Created($"{ApiRoutes.Prefix}/camas/{result.Id}", result);
            })
            .WithName("CrearCama")
            .Validate<CamaRequest>();

        camas.MapPut("/{id:int}", async (int id, CamaRequest request, IInternacionService service, CancellationToken ct) =>
            Results.Ok(await service.ActualizarCamaAsync(id, request, ct)))
            .WithName("ActualizarCama")
            .Validate<CamaRequest>();

        var group = app.MapGroup("/internaciones")
            .WithTags("Internaciones")
            .RequireAuthorization()
            .RequireMenuAccess([MenuCodes.Internacion]);

        group.MapGet("/", async (
                [AsParameters] PaginationRequest pagination,
                string? search,
                string? estado,
                IInternacionService service,
                CancellationToken ct) =>
                Results.Ok(await service.ListarAsync(pagination, search, EnumQuery.Parse<EstadoInternacion>(estado), ct)))
            .WithName("ListarInternaciones");

        group.MapGet("/{id:int}", async (int id, IInternacionService service, CancellationToken ct) =>
            Results.Ok(await service.ObtenerAsync(id, ct)))
            .WithName("ObtenerInternacion");

        group.MapPost("/", async (IngresarInternacionRequest request, IInternacionService service, CancellationToken ct) =>
            {
                var result = await service.IngresarAsync(request, ct);
                return Results.Created($"{ApiRoutes.Prefix}/internaciones/{result.Id}", result);
            })
            .WithName("IngresarInternacion")
            .Validate<IngresarInternacionRequest>();

        group.MapPost("/{id:int}/trasladar", async (
                int id, TrasladarInternacionRequest request, IInternacionService service, CancellationToken ct) =>
                Results.Ok(await service.TrasladarAsync(id, request, ct)))
            .WithName("TrasladarInternacion")
            .Validate<TrasladarInternacionRequest>();

        group.MapPost("/{id:int}/alta", async (
                int id, AltaInternacionRequest request, IInternacionService service, CancellationToken ct) =>
                Results.Ok(await service.DarAltaAsync(id, request, ct)))
            .WithName("AltaInternacion")
            .Validate<AltaInternacionRequest>();

        group.MapPost("/{id:int}/notas", async (
                int id, NotaEnfermeriaRequest request, IInternacionService service, CancellationToken ct) =>
                Results.Ok(await service.AgregarNotaAsync(id, request, ct)))
            .WithName("AgregarNotaEnfermeria")
            .Validate<NotaEnfermeriaRequest>();

        return app;
    }
}
