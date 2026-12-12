using Clinica.Api.Modules.Ventas.Venta.Dtos;
using Clinica.Api.Modules.Ventas.Venta.Enums;

namespace Clinica.Api.Modules.Ventas.Venta.Services;

public interface IVentaReporteService
{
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
}
