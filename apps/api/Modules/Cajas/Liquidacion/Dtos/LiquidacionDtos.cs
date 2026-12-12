using Clinica.Api.Modules.Cajas.Liquidacion.Entity;
using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.Cajas.Liquidacion.Dtos;

public sealed record CrearLiquidacionRequest
{
    public required int TurnoCajaId { get; init; }
    public string? Observacion { get; init; }
}

public sealed record ConfirmarLiquidacionRequest
{
    public required decimal MontoRecibido { get; init; }
    public string? Observacion { get; init; }
}

public sealed record AnularLiquidacionRequest
{
    public required string Motivo { get; init; }
}

public sealed record LiquidacionResponse : AuditableResponse
{
    public int Id { get; init; }
    public string Numero { get; init; } = string.Empty;
    public int TurnoCajaId { get; init; }
    public int ArqueoCajaId { get; init; }
    public string CajaCodigo { get; init; } = string.Empty;
    public string CajaNombre { get; init; } = string.Empty;
    public string CajeroNombre { get; init; } = string.Empty;
    public DateTime FechaHoraApertura { get; init; }
    public DateTime? FechaHoraCierre { get; init; }
    public DateTime FechaHora { get; init; }
    public decimal MontoArqueado { get; init; }
    public decimal? MontoRecibido { get; init; }
    public decimal? Diferencia { get; init; }
    public EstadoLiquidacion Estado { get; init; }
    public string? Observacion { get; init; }
    public DateTime? FechaLiquidacion { get; init; }
    public string? LiquidadoPor { get; init; }
    public string? MotivoAnulacion { get; init; }
}

/// <summary>Turno cerrado con arqueo que aún no tiene una liquidación vigente.</summary>
public sealed record TurnoPorLiquidarResponse
{
    public int TurnoCajaId { get; init; }
    public int ArqueoCajaId { get; init; }
    public string CajaCodigo { get; init; } = string.Empty;
    public string CajaNombre { get; init; } = string.Empty;
    public string CajeroNombre { get; init; } = string.Empty;
    public DateTime FechaHoraApertura { get; init; }
    public DateTime? FechaHoraCierre { get; init; }
    public decimal MontoArqueado { get; init; }
}
