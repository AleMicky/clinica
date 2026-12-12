using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;

public sealed record SignosVitalesRequest
{
    public decimal? Temperatura { get; init; }
    public int? FrecuenciaCardiaca { get; init; }
    public int? FrecuenciaRespiratoria { get; init; }
    public int? PresionSistolica { get; init; }
    public int? PresionDiastolica { get; init; }
    public int? SaturacionOxigeno { get; init; }
}

public sealed record RegistrarEmergenciaRequest
{
    public required int AdmisionId { get; init; }
    public required string MotivoConsulta { get; init; }
    public required PrioridadTriaje Prioridad { get; init; }
    public SignosVitalesRequest? Signos { get; init; }
}

public sealed record ActualizarTriajeRequest
{
    public required PrioridadTriaje Prioridad { get; init; }
    public SignosVitalesRequest? Signos { get; init; }
}

public sealed record CerrarEmergenciaRequest
{
    /// <summary>Alta, Internado o Derivado.</summary>
    public required EstadoEmergencia Estado { get; init; }
    public required string Conducta { get; init; }

    /// <summary>Cama de destino; obligatoria cuando el estado es Internado (se crea la internación).</summary>
    public int? CamaId { get; init; }
}

public sealed record EmergenciaResponse : AuditableResponse
{
    public int Id { get; init; }
    public string Numero { get; init; } = string.Empty;
    public int AdmisionId { get; init; }
    public string AdmisionNumero { get; init; } = string.Empty;
    public int PacienteId { get; init; }
    public string PacienteNombre { get; init; } = string.Empty;
    public string NumeroHistoriaClinica { get; init; } = string.Empty;
    public DateTime FechaHoraIngreso { get; init; }
    public string MotivoConsulta { get; init; } = string.Empty;
    public PrioridadTriaje Prioridad { get; init; }
    public EstadoEmergencia Estado { get; init; }
    public decimal? Temperatura { get; init; }
    public int? FrecuenciaCardiaca { get; init; }
    public int? FrecuenciaRespiratoria { get; init; }
    public int? PresionSistolica { get; init; }
    public int? PresionDiastolica { get; init; }
    public int? SaturacionOxigeno { get; init; }
    public DateTime? FechaHoraAtencion { get; init; }
    public DateTime? FechaHoraEgreso { get; init; }
    public string? Conducta { get; init; }

    /// <summary>Internación generada al cerrar como Internado.</summary>
    public int? InternacionId { get; init; }
    public string? InternacionNumero { get; init; }
}
