using Clinica.Api.Modules.RecursosHumanos.Empleado.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.RecursosHumanos.Empleado.Services;

public interface IEmpleadoService
{
    Task<PagedResult<EmpleadoResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<EmpleadoResponse> ObtenerAsync(int id,CancellationToken cancellationToken = default);

    Task<List<EmpleadoBaseInfo>> EmpleadoBase(CancellationToken cancellationToken = default);

    Task<List<EmpleadoBaseInfo>> EmpleadosPermitidos(CancellationToken cancellationToken = default);

    Task<EmpleadoResponse> CrearAsync(
        CreateEmpleadoRequest request,
        CancellationToken cancellationToken = default);

    Task<EmpleadoResponse> ActualizarAsync(
        int id,
        UpdateEmpleadoRequest request,
        CancellationToken cancellationToken = default);

    Task<EmpleadoResponse> CrearConPersonaAsync(EmpleadoPersonaRequest request, CancellationToken cancellationToken = default);

    Task<EmpleadoResponse> ActualizarConPersonaAsync(
        int id,
        EmpleadoPersonaRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task InactivarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task ActivarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<byte[]> ExportarExcelAsync(
        string? search,
        CancellationToken cancellationToken = default);
}
