using Clinica.Api.Modules.Cajas.Liquidacion.Dtos;
using Clinica.Api.Modules.Cajas.Liquidacion.Entity;
using Clinica.Api.Modules.Cajas.Liquidacion.Services;
using Clinica.Api.Shared.Authorization;
using Clinica.Api.Shared.Constants;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Shared.Validation;

namespace Clinica.Api.Modules.Cajas.Liquidacion.Endpoints;

public static class LiquidacionEndpoints
{
    public static IEndpointRouteBuilder MapLiquidacionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/liquidaciones")
            .WithTags("Liquidaciones")
            .RequireAuthorization()
            .RequireMenuAccess([MenuCodes.Liquidaciones]);

        group.MapGet("/", async (
                [AsParameters] PaginationRequest pagination,
                string? search,
                string? estado,
                ILiquidacionService service,
                CancellationToken ct) =>
                Results.Ok(await service.ListarAsync(pagination, search, EnumQuery.Parse<EstadoLiquidacion>(estado), ct)))
            .WithName("ListarLiquidaciones");

        group.MapGet("/turnos-por-liquidar", async (
                ILiquidacionService service,
                CancellationToken ct) =>
                Results.Ok(await service.ListarTurnosPorLiquidarAsync(ct)))
            .WithName("ListarTurnosPorLiquidar");

        group.MapGet("/{id:int}", async (
                int id,
                ILiquidacionService service,
                CancellationToken ct) =>
                Results.Ok(await service.ObtenerAsync(id, ct)))
            .WithName("ObtenerLiquidacion");

        group.MapPost("/", async (
                CrearLiquidacionRequest request,
                ILiquidacionService service,
                CancellationToken ct) =>
            {
                var result = await service.CrearAsync(request, ct);
                return Results.Created($"{ApiRoutes.Prefix}/liquidaciones/{result.Id}", result);
            })
            .WithName("CrearLiquidacion")
            .Validate<CrearLiquidacionRequest>();

        group.MapPost("/{id:int}/liquidar", async (
                int id,
                ConfirmarLiquidacionRequest request,
                ILiquidacionService service,
                CancellationToken ct) =>
                Results.Ok(await service.LiquidarAsync(id, request, ct)))
            .WithName("LiquidarLiquidacion")
            .Validate<ConfirmarLiquidacionRequest>();

        group.MapPost("/{id:int}/anular", async (
                int id,
                AnularLiquidacionRequest request,
                ILiquidacionService service,
                CancellationToken ct) =>
                Results.Ok(await service.AnularAsync(id, request, ct)))
            .WithName("AnularLiquidacion")
            .Validate<AnularLiquidacionRequest>();

        return app;
    }
}
