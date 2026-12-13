using Clinica.Api.Shared.Abstractions;
using PartidaEntity = Clinica.Api.Modules.Almacenes.PartidaInventario.Entity.PartidaInventario;

namespace Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity;

/// <summary>
/// Trazabilidad por partida de un detalle confirmado: cuánto movió el detalle en cada lote.
/// Una salida FEFO puede repartirse entre varias partidas; sin este registro no se podría
/// revertir con exactitud al anular el movimiento.
/// </summary>
public sealed class MovimientoInventarioPartida : AuditableEntity
{
    public int MovimientoInventarioDetalleId { get; set; }
    public MovimientoInventarioDetalle MovimientoInventarioDetalle { get; set; } = null!;

    public int PartidaInventarioId { get; set; }
    public PartidaEntity PartidaInventario { get; set; } = null!;

    public decimal Cantidad { get; set; }
}
