using Clinica.Api.Modules.AtencionClinica.CargosInsumo.Entity;
using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.AtencionClinica.CargosInsumo.Dtos;

public sealed record CargoInsumoDetalleRequest
{
    public required int ProductoId { get; init; }
    public int? PartidaInventarioId { get; init; }
    public required decimal Cantidad { get; init; }

    /// <summary>Si no se indica, se usa el precio de venta del producto.</summary>
    public decimal? PrecioUnitario { get; init; }
}

public sealed record RegistrarCargoInsumoRequest
{
    public IReadOnlyCollection<CargoInsumoDetalleRequest> Detalles { get; init; } = [];
}

public sealed record AnularCargoInsumoRequest
{
    public required string MotivoAnulacion { get; init; }
}

public sealed record CargoInsumoDetalleResponse
{
    public int Id { get; init; }
    public int ProductoId { get; init; }
    public string ProductoNombre { get; init; } = string.Empty;
    public int? PartidaInventarioId { get; init; }
    public decimal Cantidad { get; init; }
    public decimal PrecioUnitario { get; init; }
    public decimal Total { get; init; }
}

public sealed record CargoInsumoResponse : AuditableResponse
{
    public int Id { get; init; }
    public string Numero { get; init; } = string.Empty;
    public int? EmergenciaId { get; init; }
    public int? InternacionId { get; init; }
    public int PacienteId { get; init; }
    public int AlmacenId { get; init; }
    public string AlmacenNombre { get; init; } = string.Empty;
    public DateTime Fecha { get; init; }
    public decimal Total { get; init; }
    public EstadoCargoInsumo Estado { get; init; }
    public string? ComprobanteCobro { get; init; }
    public DateTime? FechaCobro { get; init; }
    public string? MotivoAnulacion { get; init; }
    public IReadOnlyCollection<CargoInsumoDetalleResponse> Detalles { get; init; } = [];
}
