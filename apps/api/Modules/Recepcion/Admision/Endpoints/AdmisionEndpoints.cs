using Clinica.Api.Shared.Authorization;
using Clinica.Api.Modules.Recepcion.Admision.Dtos;
using Clinica.Api.Modules.Recepcion.Admision.Entity;
using Clinica.Api.Modules.Recepcion.Admision.Enums;
using Clinica.Api.Modules.Recepcion.Admision.Services;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Shared.Validation;

namespace Clinica.Api.Modules.Recepcion.Admision.Endpoints;

public static class AdmisionEndpoints
{
    public static IEndpointRouteBuilder MapAdmisionEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/admisiones")
            .WithTags("Admisiones")
            .RequireAuthorization()
            .RequireMenuAccess([MenuCodes.Admisiones], MenuCodes.LecturaPacientes);

        MapAdmisiones(group);
        MapDetalles(group);

        return app;
    }

    private static void MapAdmisiones(RouteGroupBuilder group)
    {
        group.MapGet("/", ListarAsync)
            .WithName("ListarAdmisiones");

        group.MapGet("/metricas", ObtenerMetricasAsync)
            .WithName("ObtenerMetricasAdmision");

        group.MapGet("/exportar-excel", ExportarExcelAsync)
            .WithName("ExportarAdmisionesExcel");

        group.MapGet("/{id:int}", ObtenerAsync)
            .WithName("ObtenerAdmision");

        group.MapPost("/", CrearAsync)
            .WithName("CrearAdmision")
            .Validate<CreateAdmisionRequest>();

        group.MapPut("/{id:int}", ActualizarAsync)
            .WithName("ActualizarAdmision")
            .Validate<UpdateAdmisionRequest>();

        group.MapDelete("/{id:int}", EliminarAsync)
            .WithName("EliminarAdmision");

        group.MapPatch("/{id:int}/estado", CambiarEstadoAsync)
            .WithName("CambiarEstadoAdmision")
            .Validate<CambiarEstadoRequest>();

        group.MapGet("/{id:int}/pdf", GenerarPdfAsync)
            .WithName("GenerarAdmisionPdf");
    }

    private static void MapDetalles(RouteGroupBuilder group)
    {
        group.MapGet("/{admisionId:int}/detalles", ListarDetallesAsync)
            .WithName("ListarAdmisionDetalles");

        group.MapGet("/{admisionId:int}/detalles/{detalleId:int}", ObtenerDetalleAsync)
            .WithName("ObtenerAdmisionDetalle");

        group.MapPost("/{admisionId:int}/detalles", CrearDetalleAsync)
            .WithName("CrearAdmisionDetalle")
            .Validate<CreateAdmisionDetalleRequest>();

        group.MapPut("/{admisionId:int}/detalles/{detalleId:int}", ActualizarDetalleAsync)
            .WithName("ActualizarAdmisionDetalle")
            .Validate<UpdateAdmisionDetalleRequest>();

        group.MapDelete("/{admisionId:int}/detalles/{detalleId:int}", EliminarDetalleAsync)
            .WithName("EliminarAdmisionDetalle");
    }

    private static async Task<IResult> ListarAsync(
        [AsParameters] PaginationRequest pagination,
        string? search,
        EstadoAdmision? estado,
        DateOnly? fechaDesde,
        DateOnly? fechaHasta,
        int? convenioId,
        IAdmisionService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.ListarAsync(
                pagination,
                search,
                estado,
                fechaDesde,
                fechaHasta,
                convenioId,
                cancellationToken));
    }

    private static async Task<IResult> ObtenerMetricasAsync(
        string? search,
        EstadoAdmision? estado,
        DateOnly? fechaDesde,
        DateOnly? fechaHasta,
        int? convenioId,
        IAdmisionService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.ObtenerMetricasAsync(
                search,
                estado,
                fechaDesde,
                fechaHasta,
                convenioId,
                cancellationToken));
    }

    private static async Task<IResult> ExportarExcelAsync(
        string? search,
        EstadoAdmision? estado,
        DateOnly? fechaDesde,
        DateOnly? fechaHasta,
        int? convenioId,
        IAdmisionService service,
        CancellationToken cancellationToken)
    {
        var bytes = await service.ExportarExcelAsync(
            search,
            estado,
            fechaDesde,
            fechaHasta,
            convenioId,
            cancellationToken);

        var fileName = $"reporte_admisiones_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
        return Results.File(
            bytes,
            contentType: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            fileDownloadName: fileName);
    }

    private static async Task<IResult> ObtenerAsync(
        int id,
        IAdmisionService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.ObtenerAsync(
                id,
                cancellationToken));
    }

    private static async Task<IResult> CrearAsync(
        CreateAdmisionRequest request,
        IAdmisionService service,
        CancellationToken cancellationToken)
    {
        var result = await service.CrearAsync(
            request,
            cancellationToken);

        return Results.Created(
            $"/admisiones/{result.Id}",
            result);
    }

    private static async Task<IResult> ActualizarAsync(
        int id,
        UpdateAdmisionRequest request,
        IAdmisionService service,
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
        IAdmisionService service,
        CancellationToken cancellationToken)
    {
        await service.EliminarAsync(
            id,
            cancellationToken);

        return Results.NoContent();
    }

    private static async Task<IResult> CambiarEstadoAsync(
        int id,
        CambiarEstadoRequest request,
        IAdmisionService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.CambiarEstadoAsync(
                id,
                request,
                cancellationToken));
    }

    private static async Task<IResult> GenerarPdfAsync(
        int id,
        IAdmisionPdfService pdfService,
        CancellationToken cancellationToken)
    {
        var (content, fileName) = await pdfService.GenerarConNombreAsync(
            id,
            cancellationToken);

        return Results.File(
            content,
            "application/pdf",
            fileName);
    }

    private static async Task<IResult> ListarDetallesAsync(
        int admisionId,
        [AsParameters] PaginationRequest pagination,
        string? search,
        IAdmisionDetalleService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.ListarAsync(
                admisionId,
                pagination,
                search,
                cancellationToken));
    }

    private static async Task<IResult> ObtenerDetalleAsync(
        int admisionId,
        int detalleId,
        IAdmisionDetalleService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.ObtenerAsync(
                admisionId,
                detalleId,
                cancellationToken));
    }

    private static async Task<IResult> CrearDetalleAsync(
        int admisionId,
        CreateAdmisionDetalleRequest request,
        IAdmisionDetalleService service,
        CancellationToken cancellationToken)
    {
        var result = await service.CrearAsync(
            admisionId,
            request,
            cancellationToken);

        return Results.Created(
            $"/admisiones/{admisionId}/detalles/{result.Id}",
            result);
    }

    private static async Task<IResult> ActualizarDetalleAsync(
        int admisionId,
        int detalleId,
        UpdateAdmisionDetalleRequest request,
        IAdmisionDetalleService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.ActualizarAsync(
                admisionId,
                detalleId,
                request,
                cancellationToken));
    }

    private static async Task<IResult> EliminarDetalleAsync(
        int admisionId,
        int detalleId,
        IAdmisionDetalleService service,
        CancellationToken cancellationToken)
    {
        await service.EliminarAsync(
            admisionId,
            detalleId,
            cancellationToken);

        return Results.NoContent();
    }
}
