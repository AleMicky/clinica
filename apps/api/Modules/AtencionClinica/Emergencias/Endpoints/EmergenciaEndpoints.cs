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
                DateOnly? fechaDesde,
                DateOnly? fechaHasta,
                bool? soloPropio,
                IEmergenciaService service,
                CancellationToken ct) =>
                Results.Ok(await service.ListarAsync(
                    pagination, search, EnumQuery.Parse<EstadoEmergencia>(estado), soloActivas ?? false, ct, fechaDesde, fechaHasta, soloPropio ?? false)))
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

        group.MapPost("/{id:int}/iniciar-atencion", async (int id, IEmergenciaService service, CancellationToken ct) =>
            Results.Ok(await service.IniciarAtencionAsync(id, ct)))
            .WithName("IniciarAtencionEmergencia");

        group.MapPost("/{id:int}/cerrar", async (
                int id, CerrarEmergenciaRequest request, IEmergenciaService service, CancellationToken ct) =>
                Results.Ok(await service.CerrarAsync(id, request, ct)))
            .WithName("CerrarEmergencia")
            .Validate<CerrarEmergenciaRequest>();

        group.MapGet("/{id:int}/insumos", async (int id, IEmergenciaInsumoService service, CancellationToken ct) =>
            Results.Ok(await service.ListarAsync(id, ct)))
            .WithName("ListarInsumosEmergencia");

        group.MapPost("/{id:int}/insumos", async (
                int id, RegistrarEmergenciaInsumoRequest request, IEmergenciaInsumoService service, CancellationToken ct) =>
            {
                var result = await service.RegistrarAsync(id, request, ct);
                return Results.Created($"{ApiRoutes.Prefix}/emergencias/{id}/insumos/{result.Id}", result);
            })
            .WithName("RegistrarInsumoEmergencia")
            .Validate<RegistrarEmergenciaInsumoRequest>();

        group.MapPost("/{id:int}/insumos/lote", async (
                int id, RegistrarEmergenciaInsumosLoteRequest request, IEmergenciaInsumoService service, CancellationToken ct) =>
                Results.Ok(await service.RegistrarLoteAsync(id, request, ct)))
            .WithName("RegistrarInsumosLoteEmergencia")
            .Validate<RegistrarEmergenciaInsumosLoteRequest>();

        group.MapPost("/{id:int}/insumos/{insumoId:int}/anular", async (
                int id, int insumoId, AnularEmergenciaInsumoRequest request, IEmergenciaInsumoService service, CancellationToken ct) =>
                Results.Ok(await service.AnularAsync(id, insumoId, request, ct)))
            .WithName("AnularInsumoEmergencia")
            .Validate<AnularEmergenciaInsumoRequest>();

        group.MapGet("/{id:int}/servicios", async (int id, IEmergenciaServicioService service, CancellationToken ct) =>
            Results.Ok(await service.ListarAsync(id, ct)))
            .WithName("ListarServiciosEmergencia");

        group.MapPost("/{id:int}/servicios/lote", async (
                int id, RegistrarEmergenciaServiciosLoteRequest request, IEmergenciaServicioService service, CancellationToken ct) =>
                Results.Ok(await service.RegistrarLoteAsync(id, request, ct)))
            .WithName("RegistrarServiciosLoteEmergencia")
            .Validate<RegistrarEmergenciaServiciosLoteRequest>();

        group.MapPost("/{id:int}/servicios/{servicioId:int}/anular", async (
                int id, int servicioId, AnularEmergenciaServicioRequest request, IEmergenciaServicioService service, CancellationToken ct) =>
                Results.Ok(await service.AnularAsync(id, servicioId, request, ct)))
            .WithName("AnularServicioEmergencia")
            .Validate<AnularEmergenciaServicioRequest>();

        group.MapGet("/{id:int}/cuenta", async (int id, IEmergenciaCuentaService service, CancellationToken ct) =>
            Results.Ok(await service.ObtenerAsync(id, ct)))
            .WithName("ObtenerCuentaEmergencia");

        return app;
    }
}
