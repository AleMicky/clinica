using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;

public sealed record RegistrarEmergenciaRequest
{
    /// <summary>Paciente ya registrado (se busca o se registra antes desde Pacientes).</summary>
    public required int PacienteId { get; init; }

    /// <summary>Admisión opcional del paciente, si la tiene.</summary>
    public int? AdmisionId { get; init; }

    public required string MotivoConsulta { get; init; }
    public required PrioridadTriaje Prioridad { get; init; }
}

public sealed record ActualizarTriajeRequest
{
    public required PrioridadTriaje Prioridad { get; init; }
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
    public int? AdmisionId { get; init; }
    public string? AdmisionNumero { get; init; }
    public int PacienteId { get; init; }
    public string PacienteNombre { get; init; } = string.Empty;
    public string NumeroHistoriaClinica { get; init; } = string.Empty;
    public DateTime FechaHoraIngreso { get; init; }
    public string MotivoConsulta { get; init; } = string.Empty;
    public PrioridadTriaje Prioridad { get; init; }
    public EstadoEmergencia Estado { get; init; }
    public DateTime? FechaHoraAtencion { get; init; }
    public DateTime? FechaHoraEgreso { get; init; }
    public string? Conducta { get; init; }

    /// <summary>Internación generada al cerrar como Internado.</summary>
    public int? InternacionId { get; init; }
    public string? InternacionNumero { get; init; }
}
