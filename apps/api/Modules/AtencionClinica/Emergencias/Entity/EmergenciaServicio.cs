using Clinica.Api.Modules.Recepcion.Admision.Entity;
using Clinica.Api.Modules.RecursosHumanos.Medico.Entity;
using Clinica.Api.Modules.Servicios.Servicios.Entity;
using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;

public enum EstadoEmergenciaServicio
{
    Registrado = 1,
    Anulado = 2
}

/// <summary>
/// Servicio prestado en una emergencia (consulta de urgencia, curación, procedimiento...). Se cobra como
/// una línea de la admisión de la emergencia (<see cref="AdmisionDetalleId"/>).
/// </summary>
public sealed class EmergenciaServicio : AuditableEntity
{
    public int EmergenciaId { get; set; }
    public Emergencia Emergencia { get; set; } = null!;

    public int ServicioId { get; set; }
    public Servicio Servicio { get; set; } = null!;

    public int? MedicoId { get; set; }
    public Medico? Medico { get; set; }

    public decimal Cantidad { get; set; } = 1;
    public decimal PrecioUnitario { get; set; }
    public decimal Descuento { get; set; }
    public decimal Total { get; set; }

    public string? Observacion { get; set; }
    public DateTime Fecha { get; set; }
    public EstadoEmergenciaServicio Estado { get; set; } = EstadoEmergenciaServicio.Registrado;

    public int? AdmisionDetalleId { get; set; }
    public AdmisionDetalle? AdmisionDetalle { get; set; }
}
