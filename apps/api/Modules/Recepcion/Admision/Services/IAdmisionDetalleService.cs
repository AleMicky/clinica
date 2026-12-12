using Clinica.Api.Modules.Recepcion.Admision.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Recepcion.Admision.Services;

public interface IAdmisionDetalleService
{
    Task<PagedResult<AdmisionDetalleResponse>> ListarAsync(
        int admisionId,
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<AdmisionDetalleResponse> ObtenerAsync(
        int admisionId,
        int detalleId,
        CancellationToken cancellationToken = default);

    Task<AdmisionDetalleResponse> CrearAsync(
        int admisionId,
        CreateAdmisionDetalleRequest request,
        CancellationToken cancellationToken = default);

    Task<AdmisionDetalleResponse> ActualizarAsync(
        int admisionId,
        int detalleId,
        UpdateAdmisionDetalleRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int admisionId,
        int detalleId,
        CancellationToken cancellationToken = default);
}
