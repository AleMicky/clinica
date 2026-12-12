using Clinica.Api.Shared.Authorization;
using Clinica.Api.Modules.RecursosHumanos.AsignacionEmpleado.Dtos;
using Clinica.Api.Modules.RecursosHumanos.AsignacionEmpleado.Services;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Shared.Validation;

namespace Clinica.Api.Modules.RecursosHumanos.AsignacionEmpleado.Endpoints;

public static class AsignacionEmpleadoEndpoints
{
    public static IEndpointRouteBuilder MapAsignacionEmpleadoEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/asignaciones-empleado")
            .WithTags("Asignaciones de Empleado")
            .RequireAuthorization()
            .RequireMenuAccess([MenuCodes.AsignacionesEmpleado, MenuCodes.Empleados, MenuCodes.Medicos]);

        group.MapGet("/", ListarAsync).WithName("ListarAsignacionesEmpleado");
        group.MapGet("/{id:int}", ObtenerAsync).WithName("ObtenerAsignacionEmpleado");
        group.MapPost("/", CrearAsync)
            .WithName("CrearAsignacionEmpleado")
            .Validate<CreateAsignacionEmpleadoRequest>();
        group.MapPut("/{id:int}", ActualizarAsync)
            .WithName("ActualizarAsignacionEmpleado")
            .Validate<UpdateAsignacionEmpleadoRequest>();
        group.MapDelete("/{id:int}", EliminarAsync).WithName("EliminarAsignacionEmpleado");

        return app;
    }

    private static async Task<IResult> ListarAsync(
        int? empleadoId,
        [AsParameters] PaginationRequest pagination,
        string? search,
        IAsignacionEmpleadoService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.ListarAsync(
                empleadoId,
                pagination,
                search,
                cancellationToken));
    }

    private static async Task<IResult> ObtenerAsync(
        int id,
        IAsignacionEmpleadoService service,
        CancellationToken cancellationToken)
    {
        return Results.Ok(
            await service.ObtenerAsync(
                id,
                cancellationToken));
    }

    private static async Task<IResult> CrearAsync(
        CreateAsignacionEmpleadoRequest request,
        IAsignacionEmpleadoService service)
    {
        var result = await service.CrearAsync(request);

        return Results.Created(
            $"/asignaciones-empleado/{result.Id}",
            result);
    }

    private static async Task<IResult> ActualizarAsync(
        int id,
        UpdateAsignacionEmpleadoRequest request,
        IAsignacionEmpleadoService service)
    {
        return Results.Ok(
            await service.ActualizarAsync(
                id,
                request));
    }

    private static async Task<IResult> EliminarAsync(
        int id,
        IAsignacionEmpleadoService service)
    {
        await service.EliminarAsync(id);
        return Results.NoContent();
    }
}