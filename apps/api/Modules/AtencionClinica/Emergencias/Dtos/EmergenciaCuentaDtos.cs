using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Modules.Recepcion.Admision.Enums;
using Clinica.Api.Modules.Ventas.Venta.Enums;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;

public enum TipoLineaCuenta
{
    Servicio = 1,
    Insumo = 2
}

public sealed record CuentaLineaResponse
{
    public TipoLineaCuenta Tipo { get; init; }
    public int Id { get; init; }
    public string Descripcion { get; init; } = string.Empty;
    /// <summary>Médico (servicios) o almacén (insumos).</summary>
    public string? Referencia { get; init; }
    public decimal Cantidad { get; init; }
    public decimal PrecioUnitario { get; init; }
    public decimal Descuento { get; init; }
    public decimal Total { get; init; }
    public DateTime Fecha { get; init; }
}

/// <summary>Detalle de lo consumido en una emergencia y estado de su cobro.</summary>
public sealed record EmergenciaCuentaResponse
{
    public int EmergenciaId { get; init; }
    public string Numero { get; init; } = string.Empty;
    public string PacienteNombre { get; init; } = string.Empty;
    public string NumeroHistoriaClinica { get; init; } = string.Empty;
    public EstadoEmergencia Estado { get; init; }
    public DateTime FechaHoraIngreso { get; init; }
    public DateTime? FechaHoraEgreso { get; init; }

    public int? AdmisionId { get; init; }
    public string? AdmisionNumero { get; init; }
    public EstadoAdmision? AdmisionEstado { get; init; }

    public IReadOnlyCollection<CuentaLineaResponse> Lineas { get; init; } = [];
    public decimal TotalServicios { get; init; }
    public decimal TotalInsumos { get; init; }
    public decimal Total { get; init; }

    /// <summary>Internación que continúa esta cuenta (cuando el paciente pasó a internación).</summary>
    public int? InternacionId { get; init; }
    public string? InternacionNumero { get; init; }
    public bool InternacionActiva { get; init; }

    /// <summary>Otros cargos de la misma admisión (p. ej. consumos durante la internación); no incluidos en <see cref="Total"/>.</summary>
    public decimal OtrosCargos { get; init; }

    /// <summary>Venta generada al dar el alta: se cobra en Caja.</summary>
    public int? VentaId { get; init; }
    public string? VentaNumero { get; init; }
    public EstadoVenta? VentaEstado { get; init; }
}
