using Clinica.Api.Shared.Authorization;
using Clinica.Api.Modules.Cajas.DevolucionCobro.Dtos;
using Clinica.Api.Modules.Cajas.DevolucionCobro.Services;
using Clinica.Api.Shared.Constants;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Shared.Validation;

namespace Clinica.Api.Modules.Cajas.DevolucionCobro.Endpoints;

public static class DevolucionCobroEndpoints
{
    public static IEndpointRouteBuilder MapDevolucionCobroEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/devoluciones-cobro")
            .WithTags("Devoluciones de Cobro")
            .RequireAuthorization()
            .RequireMenuAccess([MenuCodes.Cobros], [MenuCodes.Cobros, MenuCodes.ReportesCobros]);

        group.MapGet("/", ListarAsync).WithName("ListarDevolucionesCobro");
        group.MapGet("/{id:int}", ObtenerAsync).WithName("ObtenerDevolucionCobro");
        group.MapPost("/", CrearAsync)
            .WithName("CrearDevolucionCobro")
            .Validate<CreateDevolucionCobroRequest>();
        group.MapPost("/{id:int}/anular", AnularAsync)
            .WithName("AnularDevolucionCobro")
            .Validate<AnularDevolucionCobroRequest>();

        return app;
    }

    private static async Task<IResult> ListarAsync(
        [AsParameters] PaginationRequest pagination,
        string? search,
        int? cobroId,
        IDevolucionCobroService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.ListarAsync(
                pagination,
                search,
                cobroId,
                cancellationToken));
    }

    private static async Task<IResult> ObtenerAsync(
        int id,
        IDevolucionCobroService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.ObtenerAsync(
                id,
                cancellationToken));
    }

    private static async Task<IResult> CrearAsync(
        CreateDevolucionCobroRequest request,
        IDevolucionCobroService service,
        CancellationToken cancellationToken)
    {
        var result = await service.CrearAsync(
            request,
            cancellationToken);

        return Results.Created(
            $"{ApiRoutes.Prefix}/devoluciones-cobro/{result.Id}",
            result);
    }

    private static async Task<IResult> AnularAsync(
        int id,
        AnularDevolucionCobroRequest request,
        IDevolucionCobroService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.AnularAsync(
                id,
                request,
                cancellationToken));
    }
}
