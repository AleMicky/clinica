namespace Clinica.Api.Modules.Cajas.CobroMostrador.Dtos;

/// <summary>Documento de otro módulo (por ejemplo una dispensación) que se cobra en caja.</summary>
public sealed record OrigenCobroMostrador
{
    /// <summary>Número del documento de origen. Se usa para enlazarlo con su cobro.</summary>
    public required string Numero { get; init; }

    /// <summary>Qué es el documento, en singular y con mayúscula inicial (p. ej. "Dispensación").</summary>
    public required string Descripcion { get; init; }

    /// <summary>Módulo que lo origina (p. ej. "Farmacia"). Aparece en las observaciones.</summary>
    public required string Etiqueta { get; init; }

    public required string ConceptoIngresoCodigo { get; init; }
    public required string ConceptoIngresoNombre { get; init; }

    /// <summary>Código del servicio con el que se factura. Por defecto, el de farmacia.</summary>
    public string? ServicioCodigo { get; init; }

    /// <summary>Nombre con el que se crea el servicio si todavía no existe.</summary>
    public string? ServicioNombre { get; init; }

    public string? ClienteNombre { get; init; }
    public int? PacienteId { get; init; }
    public int? AdmisionId { get; init; }
    public int? MedicoId { get; init; }

    public decimal Subtotal { get; init; }
    public decimal Descuento { get; init; }
    public decimal Total { get; init; }

    /// <summary>Número del cobro ya generado para este documento, si existe.</summary>
    public string? ComprobanteCobro { get; init; }

    /// <summary>Fecha en que ya se cobró el documento, si corresponde.</summary>
    public DateTime? FechaCobro { get; init; }
}
