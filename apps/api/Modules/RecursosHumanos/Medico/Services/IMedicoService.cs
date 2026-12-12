using Clinica.Api.Modules.RecursosHumanos.Medico.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.RecursosHumanos.Medico.Services;

public interface IMedicoService
{
    Task<PagedResult<MedicoResponse>> ListarAsync(
        int? empleadoId,
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<MedicoResponse> ObtenerAsync(
        int medicoId,
        CancellationToken cancellationToken = default);

    Task<MedicoResponse> CrearAsync(
        CreateMedicoRequest request,
        CancellationToken cancellationToken = default);

    Task<MedicoResponse> ActualizarAsync(
        int medicoId,
        UpdateMedicoRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int medicoId,
        CancellationToken cancellationToken = default);

    Task<byte[]> ExportarExcelAsync(
        string? search,
        int? empleadoId,
        CancellationToken cancellationToken = default);
}
