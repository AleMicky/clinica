using Clinica.Api.Modules.Ventas.Venta.Dtos;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Ventas.Venta.Services;

public interface IVentaService
{
    Task<PagedResult<VentaResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        EstadoVenta? estado = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        CancellationToken cancellationToken = default);

    Task<VentaMetricsResponse> ObtenerMetricasAsync(
        string? search = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        CancellationToken cancellationToken = default);

    Task<byte[]> ExportarExcelAsync(
        string? search,
        EstadoVenta? estado = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        CancellationToken cancellationToken = default);

    Task<VentaResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<VentaResponse> CrearAsync(
        CreateVentaRequest request,
        CancellationToken cancellationToken = default);

    Task<VentaResponse> ActualizarAsync(
        int id,
        UpdateVentaRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<VentaResponse> CambiarEstadoAsync(
    int id,
    CambiarEstadoVentaRequest request,
    CancellationToken cancellationToken = default);

    Task<VentaResponse> GenerarVentaDesdeAdmisionAsync(
        int admisionId,
        int vendedorId,
        CancellationToken cancellationToken = default);
}
