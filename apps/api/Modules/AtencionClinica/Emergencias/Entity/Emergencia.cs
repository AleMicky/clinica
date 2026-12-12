using Clinica.Api.Modules.Recepcion.Admision.Entity;
using Clinica.Api.Modules.Recepcion.Pacientes.Entity;
using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;

/// <summary>Prioridad de triaje: 1 es la más urgente.</summary>
public enum PrioridadTriaje
{
    Resucitacion = 1,
    Emergencia = 2,
    Urgencia = 3,
    MenosUrgente = 4,
    NoUrgente = 5
}

public enum EstadoEmergencia
{
    EnEspera = 1,
    EnAtencion = 2,
    Alta = 3,
    Internado = 4,
    Derivado = 5
}

public sealed class Emergencia : AuditableEntity
{
    public string Numero { get; set; } = string.Empty;

    public int AdmisionId { get; set; }
    public Admision Admision { get; set; } = null!;

    public int PacienteId { get; set; }
    public Paciente Paciente { get; set; } = null!;

    public DateTime FechaHoraIngreso { get; set; }
    public string MotivoConsulta { get; set; } = string.Empty;

    public PrioridadTriaje Prioridad { get; set; }
    public EstadoEmergencia Estado { get; set; }

    public decimal? Temperatura { get; set; }
    public int? FrecuenciaCardiaca { get; set; }
    public int? FrecuenciaRespiratoria { get; set; }
    public int? PresionSistolica { get; set; }
    public int? PresionDiastolica { get; set; }
    public int? SaturacionOxigeno { get; set; }

    public DateTime? FechaHoraAtencion { get; set; }
    public DateTime? FechaHoraEgreso { get; set; }

    /// <summary>Conducta final: observación del alta, internación o derivación.</summary>
    public string? Conducta { get; set; }
}
