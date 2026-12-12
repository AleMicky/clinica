using Clinica.Api.Modules.RecursosHumanos.Medico.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.RecursosHumanos.Medico.Services;

public interface IMedicoEspecialidadService
{
    Task<PagedResult<MedicoEspecialidadResponse>> ListarAsync(
        int empleadoId,
        int medicoId,
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<MedicoEspecialidadResponse> ObtenerAsync(
        int empleadoId,
        int medicoId,
        int id,
        CancellationToken cancellationToken = default);

    Task<MedicoEspecialidadResponse> CrearAsync(
        int empleadoId,
        int medicoId,
        CreateMedicoEspecialidadRequest request,
        CancellationToken cancellationToken = default);

    Task<MedicoEspecialidadResponse> ActualizarAsync(
        int empleadoId,
        int medicoId,
        int id,
        UpdateMedicoEspecialidadRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int empleadoId,
        int medicoId,
        int id,
        CancellationToken cancellationToken = default);
}
