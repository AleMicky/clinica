using Clinica.Api.Modules.Parametros.MetodoPago.Entity;
using Clinica.Api.Modules.Parametros.Moneda.Entity;
using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.Cajas.DevolucionCobro.Entity;

public sealed class DevolucionCobro : AuditableEntity
{
    public string Numero { get; set; } = string.Empty;

    public int CobroId { get; set; }
    public Cobro.Entity.Cobro Cobro { get; set; } = null!;

    public int TurnoCajaId { get; set; }
    public TurnoCaja.Entity.TurnoCaja TurnoCaja { get; set; } = null!;

    public int MetodoPagoId { get; set; }
    public MetodoPago MetodoPago { get; set; } = null!;

    public int MonedaId { get; set; }
    public Moneda Moneda { get; set; } = null!;

    public DateTime FechaHora { get; set; }

    /// <summary>Monto devuelto en la moneda de la devolución.</summary>
    public decimal Monto { get; set; }

    /// <summary>Tipo de cambio del pago original, con el que se devuelve.</summary>
    public decimal TipoCambio { get; set; } = 1m;

    public decimal MontoMonedaBase { get; set; }

    public string Motivo { get; set; } = string.Empty;

    /// <summary>Una devolución no se edita ni se borra: se anula (Activo = false) conservando el motivo.</summary>
    public string? MotivoAnulacion { get; set; }
    public DateTime? FechaHoraAnulacion { get; set; }
}