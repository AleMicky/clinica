using Clinica.Api.Modules.Cajas.MovimientoCaja.Dtos;

namespace Clinica.Api.Modules.Cajas.MovimientoCaja.Services;

public interface IMovimientoCajaReporteService
{
    Task<MovimientoCajaMetricsResponse> ObtenerMetricasAsync(
        string? search = null,
        int? turnoCajaId = null,
        string? naturaleza = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        bool? soloPropio = null,
        CancellationToken cancellationToken = default);

    Task<byte[]> ExportarExcelAsync(
        string? search,
        int? turnoCajaId = null,
        string? naturaleza = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        bool? soloPropio = null,
        CancellationToken cancellationToken = default);
}
