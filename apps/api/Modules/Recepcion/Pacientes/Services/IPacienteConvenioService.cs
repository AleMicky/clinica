using Clinica.Api.Modules.Recepcion.Pacientes.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Recepcion.Pacientes.Services;

public interface IPacienteConvenioService
{
    Task<PagedResult<PacienteConvenioResponse>> ListarAsync(
        int pacienteId,
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<PacienteConvenioResponse> ObtenerAsync(
        int pacienteId,
        int id,
        CancellationToken cancellationToken = default);

    Task<PacienteConvenioResponse> CrearAsync(
        int pacienteId,
        CreatePacienteConvenioRequest request,
        CancellationToken cancellationToken = default);

    Task<PacienteConvenioResponse> ActualizarAsync(
        int pacienteId,
        int id,
        UpdatePacienteConvenioRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int pacienteId,
        int id,
        CancellationToken cancellationToken = default);
}
