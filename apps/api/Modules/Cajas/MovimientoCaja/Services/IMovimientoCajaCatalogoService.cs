using Clinica.Api.Modules.Cajas.MovimientoCaja.Dtos;

namespace Clinica.Api.Modules.Cajas.MovimientoCaja.Services;

/// <summary>Catálogos de movimientos de caja: tipos (con su naturaleza) y conceptos.</summary>
public interface IMovimientoCajaCatalogoService
{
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
}
