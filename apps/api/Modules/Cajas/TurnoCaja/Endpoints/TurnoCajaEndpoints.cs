using Clinica.Api.Shared.Authorization;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Services;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Shared.Validation;

namespace Clinica.Api.Modules.Cajas.TurnoCaja.Endpoints;

public static class TurnoCajaEndpoints
{
    public static IEndpointRouteBuilder MapTurnoCajaEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/turnos-caja")
            .WithTags("Turnos de Caja")
            .RequireAuthorization()
            .RequireMenuAccess([MenuCodes.MiTurnoCaja, MenuCodes.TurnosCaja], [MenuCodes.MiTurnoCaja, MenuCodes.TurnosCaja, MenuCodes.Cobros, MenuCodes.ArqueosCierres, MenuCodes.MovimientosCaja, MenuCodes.ReportesCobros, MenuCodes.ReportesMovimientos, MenuCodes.Liquidaciones]);

        group.MapGet("/", ListarAsync)
            .WithName("ListarTurnosCaja");

        group.MapGet("/mis-turnos", ListarMisTurnosAsync)
            .WithName("ListarMisTurnosCaja");

        group.MapGet("/mi-sesion", ObtenerMiSesionAsync)
            .WithName("ObtenerMiSesionTurnoCaja");

        group.MapGet("/{id:int}", ObtenerAsync)
            .WithName("ObtenerTurnoCaja");

        group.MapGet("/{id:int}/resumen-cierre", ObtenerResumenCierreAsync)
            .WithName("ObtenerResumenCierreTurnoCaja");

        group.MapGet("/empleado/{empleadoId:int}/abierto", ObtenerAbiertoEmpleadoAsync)
            .WithName("ObtenerTurnoCajaAbiertoEmpleado");

        group.MapGet("/caja/{cajaId:int}/abierto", ObtenerAbiertoCajaAsync)
            .WithName("ObtenerTurnoCajaAbiertoCaja");

        group.MapPost("/abrir", AbrirAsync)
            .WithName("AbrirTurnoCaja")
            .Validate<AbrirTurnoCajaRequest>();

        group.MapPost("/mi-turno/abrir", AbrirMiTurnoAsync)
            .WithName("AbrirMiTurnoCaja")
            .Validate<AbrirMiTurnoCajaRequest>();

        group.MapPost("/{id:int}/cerrar", CerrarAsync)
            .WithName("CerrarTurnoCaja")
            .Validate<CerrarTurnoCajaRequest>();

        return app;
    }

    private static async Task<IResult> ListarAsync(
        [AsParameters] PaginationRequest pagination,
        string? search,
        int? cajaId,
        int? empleadoId,
        ITurnoCajaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ListarAsync(
            pagination,
            search,
            cajaId,
            empleadoId,
            cancellationToken);

        return Results.Ok(result);
    }

    private static async Task<IResult> ListarMisTurnosAsync(
        [AsParameters] PaginationRequest pagination,
        string? search,
        int? cajaId,
        bool? soloPropio,
        ITurnoCajaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ListarMisTurnosAsync(
            pagination,
            search,
            cajaId,
            soloPropio,
            cancellationToken);

        return Results.Ok(result);
    }

    private static async Task<IResult> ObtenerMiSesionAsync(
        ITurnoCajaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ObtenerMiSesionAsync(cancellationToken);

        return Results.Ok(result);
    }

    private static async Task<IResult> AbrirMiTurnoAsync(
        AbrirMiTurnoCajaRequest request,
        ITurnoCajaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.AbrirMiTurnoAsync(
            request,
            cancellationToken);

        return Results.Created(
            $"/turnos-caja/{result.Id}",
            result);
    }

    private static async Task<IResult> ObtenerAsync(
        int id,
        ITurnoCajaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ObtenerAsync(
            id,
            cancellationToken);

        return Results.Ok(result);
    }

    private static async Task<IResult> ObtenerResumenCierreAsync(
        int id,
        ITurnoCajaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ObtenerResumenCierreAsync(
            id,
            cancellationToken);

        return Results.Ok(result);
    }

    private static async Task<IResult> ObtenerAbiertoEmpleadoAsync(
        int empleadoId,
        ITurnoCajaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ObtenerTurnoAbiertoEmpleadoAsync(
            empleadoId,
            cancellationToken);

        return result is null
            ? Results.NoContent()
            : Results.Ok(result);
    }

    private static async Task<IResult> ObtenerAbiertoCajaAsync(
        int cajaId,
        ITurnoCajaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.ObtenerTurnoAbiertoCajaAsync(
            cajaId,
            cancellationToken);

        return result is null
            ? Results.NoContent()
            : Results.Ok(result);
    }

    private static async Task<IResult> AbrirAsync(
        AbrirTurnoCajaRequest request,
        ITurnoCajaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.AbrirAsync(
            request,
            cancellationToken);

        return Results.Created(
            $"/turnos-caja/{result.Id}",
            result);
    }

    private static async Task<IResult> CerrarAsync(
        int id,
        CerrarTurnoCajaRequest request,
        ITurnoCajaService service,
        CancellationToken cancellationToken)
    {
        var result = await service.CerrarAsync(
            id,
            request,
            cancellationToken);

        return Results.Ok(result);
    }
}