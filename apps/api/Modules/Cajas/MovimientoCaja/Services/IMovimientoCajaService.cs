using Clinica.Api.Modules.Cajas.MovimientoCaja.Dtos;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Entity;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Cajas.MovimientoCaja.Services;

public interface IMovimientoCajaService
{
    Task<PagedResult<MovimientoCajaResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        int? turnoCajaId = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        bool? soloPropio = null,
        CancellationToken cancellationToken = default);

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

    Task<MovimientoCajaResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<MovimientoCajaResponse> RegistrarAsync(
        RegistrarMovimientoCajaRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<TipoMovimientoCajaInfo>> ListarTiposAsync(
        string? naturaleza = null,
        CancellationToken cancellationToken = default);

    Task<TipoMovimientoCajaInfo> ObtenerTipoAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<TipoMovimientoCajaInfo> CrearTipoAsync(
        CreateTipoMovimientoCajaRequest request,
        CancellationToken cancellationToken = default);

    Task<TipoMovimientoCajaInfo> ActualizarTipoAsync(
        int id,
        UpdateTipoMovimientoCajaRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarTipoAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<ConceptoMovimientoCajaInfo>> ListarConceptosAsync(
        int? tipoMovimientoCajaId = null,
        CancellationToken cancellationToken = default);

    Task<ConceptoMovimientoCajaInfo> ObtenerConceptoAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<ConceptoMovimientoCajaInfo> CrearConceptoAsync(
        CreateConceptoMovimientoCajaRequest request,
        CancellationToken cancellationToken = default);

    Task<ConceptoMovimientoCajaInfo> ActualizarConceptoAsync(
        int id,
        UpdateConceptoMovimientoCajaRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarConceptoAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default);
}
