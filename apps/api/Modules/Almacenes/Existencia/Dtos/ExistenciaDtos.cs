using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.Almacenes.Existencia.Dtos;

/// <summary>
/// Crea el registro vacío de un producto en un almacén. Las cantidades y el costo promedio
/// no se envían: solo cambian mediante movimientos de inventario.
/// </summary>
public sealed record CreateExistenciaRequest
{
    public required int AlmacenId { get; init; }
    public required int ProductoId { get; init; }
}

public sealed record ExistenciaResponse : AuditableResponse
{
    public int Id { get; init; }

    public int AlmacenId { get; init; }
    public string? AlmacenNombre { get; init; }

    public int ProductoId { get; init; }
    public string? ProductoNombre { get; init; }
    public string? ProductoCodigo { get; init; }

    public decimal Cantidad { get; init; }
    public decimal CantidadReservada { get; init; }
    public decimal CantidadDisponible { get; init; }
    public decimal CostoPromedio { get; init; }
    public decimal ValorInventario { get; init; }
}
