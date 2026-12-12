using Clinica.Api.Modules.RecursosHumanos.Medico.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.RecursosHumanos.Medico.Services;

public interface IMedicoServicioAcuerdoService
{
    Task<PagedResult<MedicoServicioAcuerdoResponse>> ListarAsync(
        int empleadoId,
        int medicoId,
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<MedicoServicioAcuerdoResponse> ObtenerAsync(
        int empleadoId,
        int medicoId,
        int id,
        CancellationToken cancellationToken = default);

    Task<MedicoServicioAcuerdoResponse> CrearAsync(
        int empleadoId,
        int medicoId,
        CreateMedicoServicioAcuerdoRequest request,
        CancellationToken cancellationToken = default);

    Task<MedicoServicioAcuerdoResponse> ActualizarAsync(
        int empleadoId,
        int medicoId,
        int id,
        UpdateMedicoServicioAcuerdoRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int empleadoId,
        int medicoId,
        int id,
        CancellationToken cancellationToken = default);
}
