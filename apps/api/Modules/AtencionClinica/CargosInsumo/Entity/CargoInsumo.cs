using Clinica.Api.Modules.Almacenes.Almacen.Entity;
using Clinica.Api.Modules.Almacenes.Producto.Entity;
using Clinica.Api.Modules.Recepcion.Pacientes.Entity;
using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.AtencionClinica.CargosInsumo.Entity;

public enum EstadoCargoInsumo
{
    PendienteCobro = 1,
    Pagado = 2,
    Anulado = 3
}

/// <summary>
/// Insumos que se usaron en una emergencia o internación. El stock sale al registrarlos
/// y el importe queda pendiente de cobro en Caja.
/// </summary>
public sealed class CargoInsumo : AuditableEntity
{
    public string Numero { get; set; } = string.Empty;

    /// <summary>Origen: una emergencia o una internación (una de las dos).</summary>
    public int? EmergenciaId { get; set; }
    public int? InternacionId { get; set; }

    public int PacienteId { get; set; }
    public Paciente Paciente { get; set; } = null!;
    public int? AdmisionId { get; set; }

    public int AlmacenId { get; set; }
    public Almacen Almacen { get; set; } = null!;

    public DateTime Fecha { get; set; }
    public decimal Total { get; set; }
    public EstadoCargoInsumo Estado { get; set; }

    public string? ComprobanteCobro { get; set; }
    public DateTime? FechaCobro { get; set; }
    public int? MovimientoInventarioId { get; set; }
    public string? MotivoAnulacion { get; set; }

    public ICollection<CargoInsumoDetalle> Detalles { get; set; } = [];
}

public sealed class CargoInsumoDetalle : AuditableEntity
{
    public int CargoInsumoId { get; set; }
    public CargoInsumo CargoInsumo { get; set; } = null!;

    public int ProductoId { get; set; }
    public Producto Producto { get; set; } = null!;
    public int? PartidaInventarioId { get; set; }

    public decimal Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal Total { get; set; }
}
