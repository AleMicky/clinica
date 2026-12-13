using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.Cajas.DevolucionCobro.Dtos;

/// <summary>
/// Devuelve dinero de un cobro. El turno (el abierto del usuario que devuelve), la fecha y el tipo de
/// cambio (el del pago original) los fija el servidor.
/// </summary>
public sealed record CreateDevolucionCobroRequest
{
    public required int CobroId { get; init; }
    public required int MetodoPagoId { get; init; }
    public required int MonedaId { get; init; }
    public required decimal Monto { get; init; }
    public required string Motivo { get; init; }
}

public sealed record AnularDevolucionCobroRequest
{
    public required string Motivo { get; init; }
}

public sealed record DevolucionCobroResponse : AuditableResponse
{
    public int Id { get; init; }
    public string Numero { get; init; } = string.Empty;
    public CobroInfo? Cobro { get; init; }
    public TurnoCajaInfo? TurnoCaja { get; init; }
    public MetodoPagoInfo? MetodoPago { get; init; }
    public MonedaInfo? Moneda { get; init; }
    public DateTime FechaHora { get; init; }
    public decimal Monto { get; init; }
    public decimal TipoCambio { get; init; }
    public decimal MontoMonedaBase { get; init; }
    public string Motivo { get; init; } = string.Empty;
    public string? MotivoAnulacion { get; init; }
    public DateTime? FechaHoraAnulacion { get; init; }
}

public sealed record CobroInfo
{
    public int Id { get; init; }
    public string Numero { get; init; } = string.Empty;
    public DateTime FechaHora { get; init; }
    public decimal Total { get; init; }
    public EstadoCobro Estado { get; init; }
}

public sealed record MetodoPagoInfo
{
    public int Id { get; init; }
    public string Codigo { get; init; } = string.Empty;
    public string Nombre { get; init; } = string.Empty;
}

public sealed record MonedaInfo
{
    public int Id { get; init; }
    public string Codigo { get; init; } = string.Empty;
    public string Nombre { get; init; } = string.Empty;
    public string? Simbolo { get; init; }
}
