using Clinica.Api.Modules.Cajas.Cobro.Dtos;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Cajas.Cobro.Services;

public interface ICobroService
{
    Task<PagedResult<CobroResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        EstadoCobro? estado = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        CancellationToken cancellationToken = default);

    Task<CobroMetricsResponse> ObtenerMetricasAsync(
        string? search = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        CancellationToken cancellationToken = default);

    Task<byte[]> ExportarExcelAsync(
        string? search,
        EstadoCobro? estado = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        CancellationToken cancellationToken = default);

    Task<CobroResponse> ObtenerAsync(int id, CancellationToken cancellationToken = default);

    Task<CobroResponse> GenerarDesdeVentaAsync(GenerarCobroDesdeVentaRequest request,
        CancellationToken cancellationToken = default);

    Task<CobroResponse> ConfirmarAsync(
        int id,
        ConfirmarCobroRequest request,
        CancellationToken cancellationToken = default);

    Task<CobroResponse> AnularAsync(
        int id,
        AnularCobroRequest request,
        CancellationToken cancellationToken = default);
}
