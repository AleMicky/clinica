using Clinica.Api.Modules.AtencionClinica.CargosInsumo.Dtos;
using Clinica.Api.Modules.AtencionClinica.CargosInsumo.Services;
using Clinica.Api.Shared.Authorization;
using Clinica.Api.Shared.Constants;
using Clinica.Api.Shared.Validation;

namespace Clinica.Api.Modules.AtencionClinica.CargosInsumo.Endpoints;

public static class CargoInsumoEndpoints
{
    public static IEndpointRouteBuilder MapCargoInsumoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/cargos-insumo")
            .WithTags("Cargos de insumos")
            .RequireAuthorization()
            .RequireMenuAccess([MenuCodes.Emergencias, MenuCodes.Internacion]);

        group.MapGet("/emergencia/{emergenciaId:int}", async (int emergenciaId, ICargoInsumoService service, CancellationToken ct) =>
            Results.Ok(await service.ListarPorEmergenciaAsync(emergenciaId, ct)))
            .WithName("ListarCargosInsumoEmergencia");

        group.MapGet("/internacion/{internacionId:int}", async (int internacionId, ICargoInsumoService service, CancellationToken ct) =>
            Results.Ok(await service.ListarPorInternacionAsync(internacionId, ct)))
            .WithName("ListarCargosInsumoInternacion");

        // Productos con stock del almacén de urgencias (emergencia) u hospitalización (internación).
        group.MapGet("/stock", async (string origen, string? search, ICargoInsumoService service, CancellationToken ct) =>
            Results.Ok(await service.ListarStockAsync(origen, search, ct)))
            .WithName("ListarStockCargosInsumo");

        group.MapPost("/emergencia/{emergenciaId:int}", async (
                int emergenciaId, RegistrarCargoInsumoRequest request, ICargoInsumoService service, CancellationToken ct) =>
                Results.Ok(await service.RegistrarEnEmergenciaAsync(emergenciaId, request, ct)))
            .WithName("RegistrarCargoInsumoEmergencia")
            .Validate<RegistrarCargoInsumoRequest>();

        group.MapPost("/internacion/{internacionId:int}", async (
                int internacionId, RegistrarCargoInsumoRequest request, ICargoInsumoService service, CancellationToken ct) =>
                Results.Ok(await service.RegistrarEnInternacionAsync(internacionId, request, ct)))
            .WithName("RegistrarCargoInsumoInternacion")
            .Validate<RegistrarCargoInsumoRequest>();

        group.MapPost("/{id:int}/enviar-caja", async (int id, ICargoInsumoService service, CancellationToken ct) =>
            Results.Ok(await service.EnviarACajaAsync(id, ct)))
            .WithName("EnviarCargoInsumoACaja");

        group.MapPost("/{id:int}/anular", async (
                int id, AnularCargoInsumoRequest request, ICargoInsumoService service, CancellationToken ct) =>
                Results.Ok(await service.AnularAsync(id, request, ct)))
            .WithName("AnularCargoInsumo")
            .Validate<AnularCargoInsumoRequest>();

        return app;
    }
}
