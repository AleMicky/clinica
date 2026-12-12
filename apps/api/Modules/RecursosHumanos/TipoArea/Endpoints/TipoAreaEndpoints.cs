using Clinica.Api.Shared.Authorization;
using Clinica.Api.Modules.RecursosHumanos.TipoArea.Dtos;
using Clinica.Api.Modules.RecursosHumanos.TipoArea.Services;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.RecursosHumanos.TipoArea.Endpoints;

public static class TipoAreaEndpoints
{
    public static IEndpointRouteBuilder MapTipoAreaEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/tipos-area")
            .WithTags("Tipos de Área")
            .RequireAuthorization()
            .RequireMenuAccess([MenuCodes.TiposArea], []);

        group.MapGet("/", ListarAsync).WithName("ListarTiposArea");
        group.MapGet("/{id:int}", ObtenerAsync).WithName("ObtenerTipoArea");
        group.MapPost("/", CrearAsync).WithName("CrearTipoArea");
        group.MapPut("/{id:int}", ActualizarAsync).WithName("ActualizarTipoArea");
        group.MapDelete("/{id:int}", EliminarAsync).WithName("EliminarTipoArea");

        return app;
    }

    private static async Task<IResult> ListarAsync(
        [AsParameters] PaginationRequest pagination,
        string? search,
        ITipoAreaService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.ListarAsync(
                pagination,
                search,
                cancellationToken));
    }

    private static async Task<IResult> ObtenerAsync(
        int id,
        ITipoAreaService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.ObtenerAsync(
                id,
                cancellationToken));
    }

    private static async Task<IResult> CrearAsync(
        CreateTipoAreaRequest request,
        ITipoAreaService service)
    {
        var result = await service.CrearAsync(request);

        return Results.Created(
            $"/tipos-area/{result.Id}",
            result);
    }

    private static async Task<IResult> ActualizarAsync(
        int id,
        UpdateTipoAreaRequest request,
        ITipoAreaService service)
    {
        return Results.Ok(
            await service.ActualizarAsync(
                id,
                request));
    }

    private static async Task<IResult> EliminarAsync(
        int id,
        ITipoAreaService service)
    {
        await service.EliminarAsync(id);
        return Results.NoContent();
    }
}