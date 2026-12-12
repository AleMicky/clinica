using Clinica.Api.Shared.Authorization;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Services;
using Clinica.Api.Shared.Constants;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Shared.Validation;

namespace Clinica.Api.Modules.Cajas.ArqueoCaja.Endpoints;

public static class ArqueoCajaEndpoints
{
    public static IEndpointRouteBuilder MapArqueoCajaEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/arqueos-caja")
            .WithTags("Arqueos de Caja")
            .RequireAuthorization()
            .RequireMenuAccess([MenuCodes.ArqueosCierres, MenuCodes.TurnosCaja, MenuCodes.MiTurnoCaja], [MenuCodes.ArqueosCierres, MenuCodes.TurnosCaja, MenuCodes.MiTurnoCaja, MenuCodes.ReportesCobros, MenuCodes.Liquidaciones]);

        group.MapGet("/", ListarAsync)
            .WithName("ListarArqueosCaja");

        group.MapGet("/{id:int}", ObtenerAsync)
            .WithName("ObtenerArqueoCaja");

        group.MapGet(
                "/turnos/{turnoCajaId:int}/resumen",
                ObtenerResumenAsync)
            .WithName("ObtenerResumenArqueoCaja");

        group.MapPost("/", RegistrarAsync)
            .WithName("RegistrarArqueoCaja")
            .Validate<RegistrarArqueoCajaRequest>();

        return app;
    }

    private static async Task<IResult> ListarAsync(
        [AsParameters] PaginationRequest pagination,
        string? search,
        int? turnoCajaId,
        bool? soloPropio,
        IArqueoCajaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ListarAsync(
            pagination,
            search,
            turnoCajaId,
            soloPropio,
            cancellationToken);

        return Results.Ok(result);
    }

    private static async Task<IResult> ObtenerAsync(
        int id,
        IArqueoCajaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ObtenerAsync(
            id,
            cancellationToken);

        return Results.Ok(result);
    }

    private static async Task<IResult> ObtenerResumenAsync(
        int turnoCajaId,
        IArqueoCajaService service,
        CancellationToken cancellationToken)
    {
        var result =
            await service.ObtenerResumenAsync(
                turnoCajaId,
                cancellationToken);

        return Results.Ok(result);
    }

    private static async Task<IResult> RegistrarAsync(
        RegistrarArqueoCajaRequest request,
        IArqueoCajaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.RegistrarAsync(
            request,
            cancellationToken);

        return Results.Created(
            $"{ApiRoutes.Prefix}/arqueos-caja/{result.Id}",
            result);
    }
}