using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Modules.Farmacia.Dispensacion.Enums;
using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;

public sealed record RegistrarEmergenciaInsumoRequest
{
    /// <summary>Almacén del que sale el insumo (p. ej. la farmacia de urgencias).</summary>
    public required int AlmacenId { get; init; }
    public required int ProductoId { get; init; }
    public required decimal Cantidad { get; init; }
    public string? Observacion { get; init; }
}

public sealed record RegistrarEmergenciaInsumosLoteRequest
{
    /// <summary>Varios productos a la vez: se registran todos o ninguno.</summary>
    public IReadOnlyCollection<RegistrarEmergenciaInsumoRequest> Insumos { get; init; } = [];
}

public sealed record AnularEmergenciaInsumoRequest
{
    public required string MotivoAnulacion { get; init; }
}

public sealed record EmergenciaInsumoResponse : AuditableResponse
{
    public int Id { get; init; }
    public int EmergenciaId { get; init; }
    public int AlmacenId { get; init; }
    public string? AlmacenNombre { get; init; }
    public int ProductoId { get; init; }
    public string? ProductoNombre { get; init; }
    public decimal Cantidad { get; init; }
    public string? Observacion { get; init; }
    public DateTime Fecha { get; init; }
    public EstadoEmergenciaInsumo Estado { get; init; }
    public decimal PrecioUnitario { get; init; }
    public decimal Total { get; init; }

    /// <summary>Dispensación de urgencia que cobra y descuenta el insumo.</summary>
    public int? DispensacionId { get; init; }
    public string? DispensacionNumero { get; init; }
    public EstadoDispensacion? DispensacionEstado { get; init; }
}
