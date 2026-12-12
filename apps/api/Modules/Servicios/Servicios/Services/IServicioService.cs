using Clinica.Api.Modules.Servicios.Servicios.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Servicios.Servicios.Services;

public interface IServicioService
{
    Task<PagedResult<ServicioResponse>> ListarAsync(
        int categoriaId,
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<ServicioResponse> ObtenerAsync(
        int categoriaId,
        int servicioId,
        CancellationToken cancellationToken = default);

    Task<List<ServicioTarifarioResponse>> ServicioTarifarioAsync(
        int categoriaId,
        int? tarifarioId = null,
        CancellationToken cancellationToken = default);

    Task<ServicioResponse> CrearAsync(
        int categoriaId,
        CreateServicioRequest request,
        CancellationToken cancellationToken = default);

    Task<ServicioResponse> ActualizarAsync(
        int categoriaId,
        int servicioId,
        UpdateServicioRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int categoriaId,
        int servicioId,
        CancellationToken cancellationToken = default);
}
