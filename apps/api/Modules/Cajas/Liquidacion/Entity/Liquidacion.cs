using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.Cajas.Liquidacion.Entity;

/// <summary>
/// Entrega del efectivo de un turno de caja cerrado y arqueado a caja central / tesorería.
/// </summary>
public sealed class Liquidacion : AuditableEntity
{
    public string Numero { get; set; } = string.Empty;

    public int TurnoCajaId { get; set; }
    public TurnoCaja.Entity.TurnoCaja TurnoCaja { get; set; } = null!;

    public int ArqueoCajaId { get; set; }
    public ArqueoCaja.Entity.ArqueoCaja ArqueoCaja { get; set; } = null!;

    public DateTime FechaHora { get; set; }

    /// <summary>Total contado en el arqueo del turno (lo que la caja declara entregar).</summary>
    public decimal MontoArqueado { get; set; }

    /// <summary>Monto efectivamente recibido por tesorería (solo al liquidar).</summary>
    public decimal? MontoRecibido { get; set; }

    /// <summary>MontoRecibido - MontoArqueado (solo al liquidar).</summary>
    public decimal? Diferencia { get; set; }

    public EstadoLiquidacion Estado { get; set; }

    public string? Observacion { get; set; }

    public DateTime? FechaLiquidacion { get; set; }

    public string? LiquidadoPor { get; set; }

    public string? MotivoAnulacion { get; set; }
}
