using Clinica.Api.Modules.Seguridad.OpcionMenu.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Seguridad.OpcionMenu.Services;

public interface IOpcionMenuService
{
    Task<PagedResult<OpcionMenuResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<OpcionMenuResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<OpcionMenuResponse> CrearAsync(
        CreateOpcionMenuRequest request,
        CancellationToken cancellationToken = default);

    Task<OpcionMenuResponse> ActualizarAsync(
        int id,
        UpdateOpcionMenuRequest request,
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

    Task<IReadOnlyCollection<OpcionMenuTreeResponse>> ObtenerArbolAsync(
        CancellationToken cancellationToken = default);
}
