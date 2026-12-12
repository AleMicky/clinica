using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Shared.Crud;

public interface ICrudService<in TCreateRequest, in TUpdateRequest, TResponse>
{
    Task<PagedResult<TResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<TResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<TResponse> CrearAsync(
        TCreateRequest request,
        CancellationToken cancellationToken = default);

    Task<TResponse> ActualizarAsync(
        int id,
        TUpdateRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Eliminación lógica: marca el registro como inactivo.</summary>
    Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task ActivarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task InactivarAsync(
        int id,
        CancellationToken cancellationToken = default);
}
