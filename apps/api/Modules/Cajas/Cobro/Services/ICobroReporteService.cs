using Clinica.Api.Modules.Cajas.Cobro.Dtos;
using Clinica.Api.Modules.Cajas.Cobro.Enums;

namespace Clinica.Api.Modules.Cajas.Cobro.Services;

public interface ICobroReporteService
{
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
}
