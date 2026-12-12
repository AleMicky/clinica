using Clinica.Api.Modules.Recepcion.Pacientes.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Recepcion.Pacientes.Services;

public interface IPacienteService
{
    Task<PagedResult<PacienteResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<PacienteResponse> ObtenerAsync(int id, CancellationToken cancellationToken = default);

    Task<PacienteResponse> CrearAsync(
        CreatePacienteRequest request,
        CancellationToken cancellationToken = default);

    Task<PacienteResponse> ActualizarAsync(
        int id,
        UpdatePacienteRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(int id, CancellationToken cancellationToken = default);
}
