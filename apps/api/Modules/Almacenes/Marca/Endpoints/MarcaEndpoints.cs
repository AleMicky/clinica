using Clinica.Api.Shared.Authorization;
using Clinica.Api.Modules.Almacenes.Marca.Dtos;
using Clinica.Api.Modules.Almacenes.Marca.Services;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Shared.Validation;
using Microsoft.AspNetCore.Mvc;

namespace Clinica.Api.Modules.Almacenes.Marca.Endpoints;

public static class MarcaEndpoints
{
    public static IEndpointRouteBuilder MapMarcaEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/marcas")
            .WithTags("Marcas")
            .RequireAuthorization()
            .RequireMenuAccess([MenuCodes.Marcas], []);

        group.MapGet("/", ListarAsync)
            .WithName("ListarMarcas");

        group.MapGet("/{id:int}", ObtenerAsync)
            .WithName("ObtenerMarca");

        group.MapPost("/", CrearAsync)
            .WithName("CrearMarca")
            .Validate<CreateMarcaRequest>();

        group.MapPut("/{id:int}", ActualizarAsync)
            .WithName("ActualizarMarca")
            .Validate<UpdateMarcaRequest>();

        group.MapDelete("/{id:int}", EliminarAsync)
            .WithName("EliminarMarca");

        group.MapPost("/eliminar-multiple", EliminarMultiplesAsync)
            .WithName("EliminarMultiplesMarcas")
            .Validate<DeleteMarcasRequest>();

        return app;
    }

    private static async Task<IResult> ListarAsync(
        [AsParameters] PaginationRequest pagination,
        string? search,
        IMarcaService service,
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
        IMarcaService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.ObtenerAsync(
                id,
                cancellationToken));
    }

    private static async Task<IResult> CrearAsync(
        CreateMarcaRequest request,
        IMarcaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.CrearAsync(
            request,
            cancellationToken);

        return Results.Created(
            $"/marcas/{result.Id}",
            result);
    }

    private static async Task<IResult> ActualizarAsync(
        int id,
        UpdateMarcaRequest request,
        IMarcaService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.ActualizarAsync(
                id,
                request,
                cancellationToken));
    }

    private static async Task<IResult> EliminarAsync(
        int id,
        IMarcaService service,
        CancellationToken cancellationToken)
    {
        await service.EliminarAsync(
            id,
            cancellationToken);

        return Results.NoContent();
    }

    private static async Task<IResult> EliminarMultiplesAsync(
        [FromBody] DeleteMarcasRequest request,
        IMarcaService service,
        CancellationToken cancellationToken)
    {
        var count = await service.EliminarMultiplesAsync(
            request.Ids,
            cancellationToken);

        return Results.Ok(new DeleteMultipleMarcasResponse
        {
            Eliminados = count,
            Message = $"{count} {(count == 1 ? "marca eliminada" : "marcas eliminadas")} correctamente."
        });
    }
}
