using Clinica.Api.Shared.Abstractions;
using DispensacionEntity = Clinica.Api.Modules.Farmacia.Dispensacion.Entity.Dispensacion;
using AlmacenEntity = Clinica.Api.Modules.Almacenes.Almacen.Entity.Almacen;
using ProductoEntity = Clinica.Api.Modules.Almacenes.Producto.Entity.Producto;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;

public enum EstadoEmergenciaInsumo
{
    Registrado = 1,
    Anulado = 2
}

/// <summary>
/// Medicamento o insumo usado en una emergencia. Se cobra y descuenta del almacén a través de una
/// dispensación de tipo Urgencia (<see cref="DispensacionId"/>): ella reserva el stock, genera el cobro
/// (o el cargo en la admisión) y, al entregarse, el movimiento de inventario. Anularlo anula la dispensación.
/// </summary>
public sealed class EmergenciaInsumo : AuditableEntity
{
    public int EmergenciaId { get; set; }
    public Emergencia Emergencia { get; set; } = null!;

    public int AlmacenId { get; set; }
    public AlmacenEntity Almacen { get; set; } = null!;

    public int ProductoId { get; set; }
    public ProductoEntity Producto { get; set; } = null!;

    public decimal Cantidad { get; set; }
    public string? Observacion { get; set; }
    public DateTime Fecha { get; set; }

    public EstadoEmergenciaInsumo Estado { get; set; } = EstadoEmergenciaInsumo.Registrado;

    /// <summary>Precio de venta del producto al momento del registro.</summary>
    public decimal PrecioUnitario { get; set; }

    public int? DispensacionId { get; set; }
    public DispensacionEntity? Dispensacion { get; set; }
}
