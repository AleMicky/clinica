using Clinica.Api.Modules.Parametros.Catalogo.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Parametros.Catalogo.Services;

public interface ICatalogoItemService
{
    Task<PagedResult<CatalogoItemResponse>> ListarAsync(
        int grupoId,
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<PagedResult<CatalogoItemResponse>> ListarPorCodigoAsync(
        string codigo,
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<CatalogoItemResponse> ObtenerAsync(
        int grupoId,
        int itemId,
        CancellationToken cancellationToken = default);

    Task<CatalogoItemResponse> CrearAsync(
        int grupoId,
        CreateCatalogoItemRequest request,
        CancellationToken cancellationToken = default);

    Task<CatalogoItemResponse> ActualizarAsync(
        int grupoId,
        int itemId,
        UpdateCatalogoItemRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(int grupoId, int itemId, CancellationToken cancellationToken = default);
}
