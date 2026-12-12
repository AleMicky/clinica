using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Entity;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Cajas.ArqueoCaja.Services;

public interface IArqueoCajaService
{
    Task<PagedResult<ArqueoCajaResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        int? turnoCajaId = null,
        bool? soloPropio = null,
        CancellationToken cancellationToken = default);

    Task<ArqueoCajaResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<ArqueoCajaResumenResponse> ObtenerResumenAsync(
        int turnoCajaId,
        CancellationToken cancellationToken = default);

    Task<ArqueoCajaResponse> RegistrarAsync(
        RegistrarArqueoCajaRequest request,
        CancellationToken cancellationToken = default);
}
