using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;

public sealed record RegistrarEmergenciaServicioRequest
{
    public required int ServicioId { get; init; }
    public int? MedicoId { get; init; }
    public decimal Cantidad { get; init; } = 1;
    public required decimal PrecioUnitario { get; init; }
    public decimal Descuento { get; init; }
    public string? Observacion { get; init; }
}

public sealed record RegistrarEmergenciaServiciosLoteRequest
{
    /// <summary>Varios servicios a la vez: se registran todos o ninguno.</summary>
    public IReadOnlyCollection<RegistrarEmergenciaServicioRequest> Servicios { get; init; } = [];
}

public sealed record AnularEmergenciaServicioRequest
{
    public required string MotivoAnulacion { get; init; }
}

public sealed record EmergenciaServicioResponse : AuditableResponse
{
    public int Id { get; init; }
    public int EmergenciaId { get; init; }
    public int ServicioId { get; init; }
    public string? ServicioCodigo { get; init; }
    public string? ServicioNombre { get; init; }
    public int? MedicoId { get; init; }
    public string? MedicoNombre { get; init; }
    public decimal Cantidad { get; init; }
    public decimal PrecioUnitario { get; init; }
    public decimal Descuento { get; init; }
    public decimal Total { get; init; }
    public string? Observacion { get; init; }
    public DateTime Fecha { get; init; }
    public EstadoEmergenciaServicio Estado { get; init; }
}
