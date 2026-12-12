using Clinica.Api.Modules.Recepcion.Admision.Entity;
using Clinica.Api.Modules.Recepcion.Pacientes.Entity;
using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;

public enum EstadoInternacion
{
    Activa = 1,
    Alta = 2
}

public sealed class Internacion : AuditableEntity
{
    public string Numero { get; set; } = string.Empty;

    /// <summary>Nula cuando la internación nace de una emergencia sin admisión.</summary>
    public int? AdmisionId { get; set; }
    public Admision? Admision { get; set; }

    public int PacienteId { get; set; }
    public Paciente Paciente { get; set; } = null!;

    /// <summary>Emergencia de origen cuando la internación nace al cerrar una emergencia como Internado.</summary>
    public int? EmergenciaId { get; set; }

    public int CamaId { get; set; }
    public Cama Cama { get; set; } = null!;

    public DateTime FechaIngreso { get; set; }
    public string MotivoIngreso { get; set; } = string.Empty;
    public string? Diagnostico { get; set; }

    public EstadoInternacion Estado { get; set; }

    public DateTime? FechaAlta { get; set; }
    public string? MotivoAlta { get; set; }

    public ICollection<NotaEnfermeria> Notas { get; set; } = [];
}
