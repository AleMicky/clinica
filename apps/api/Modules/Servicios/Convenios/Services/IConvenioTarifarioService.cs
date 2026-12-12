using Clinica.Api.Modules.Servicios.Convenios.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Servicios.Convenios.Services;

public interface IConvenioTarifarioService
{
    Task<PagedResult<ConvenioTarifarioResponse>> ListarAsync(
        int convenioId,
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<ConvenioTarifarioResponse> ObtenerAsync(
        int convenioId,
        int convenioTarifarioId,
        CancellationToken cancellationToken = default);

    Task<ConvenioTarifarioResponse> CrearAsync(
        int convenioId,
        CreateConvenioTarifarioRequest request,
        CancellationToken cancellationToken = default);

    Task<ConvenioTarifarioResponse> ActualizarAsync(
        int convenioId,
        int convenioTarifarioId,
        UpdateConvenioTarifarioRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int convenioId,
        int convenioTarifarioId,
        CancellationToken cancellationToken = default);
}
