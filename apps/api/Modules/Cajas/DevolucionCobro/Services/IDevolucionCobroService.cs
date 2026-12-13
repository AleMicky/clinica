using Clinica.Api.Modules.Cajas.DevolucionCobro.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Cajas.DevolucionCobro.Services;

public interface IDevolucionCobroService
{
    Task<PagedResult<DevolucionCobroResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        int? cobroId = null,
        CancellationToken cancellationToken = default);

    Task<DevolucionCobroResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<DevolucionCobroResponse> CrearAsync(
        CreateDevolucionCobroRequest request,
        CancellationToken cancellationToken = default);

    Task<DevolucionCobroResponse> AnularAsync(
        int id,
        AnularDevolucionCobroRequest request,
        CancellationToken cancellationToken = default);
}
