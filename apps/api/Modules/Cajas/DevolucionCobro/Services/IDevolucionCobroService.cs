using Clinica.Api.Modules.Cajas.DevolucionCobro.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Cajas.DevolucionCobro.Services;

public interface IDevolucionCobroService
{
    Task<PagedResult<DevolucionCobroResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<DevolucionCobroResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<DevolucionCobroResponse> CrearAsync(
        CreateDevolucionCobroRequest request,
        CancellationToken cancellationToken = default);

    Task<DevolucionCobroResponse> ActualizarAsync(
        int id,
        UpdateDevolucionCobroRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default);
}
