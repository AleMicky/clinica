using Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;
using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.AtencionClinica.Internaciones.Dtos;

public sealed record CamaRequest
{
    public required string Codigo { get; init; }
    public string? Ubicacion { get; init; }
    public required EstadoCama Estado { get; init; }
}

public sealed record CamaResponse : AuditableResponse
{
    public int Id { get; init; }
    public string Codigo { get; init; } = string.Empty;
    public string? Ubicacion { get; init; }
    public EstadoCama Estado { get; init; }
}

public sealed record IngresarInternacionRequest
{
    public required int AdmisionId { get; init; }
    public required int CamaId { get; init; }
    public required string MotivoIngreso { get; init; }
    public string? Diagnostico { get; init; }
}

public sealed record TrasladarInternacionRequest
{
    public required int CamaId { get; init; }
}

public sealed record AltaInternacionRequest
{
    public required string MotivoAlta { get; init; }
}

public sealed record NotaEnfermeriaRequest
{
    public required string Nota { get; init; }
    public decimal? Temperatura { get; init; }
    public int? FrecuenciaCardiaca { get; init; }
    public int? FrecuenciaRespiratoria { get; init; }
    public int? PresionSistolica { get; init; }
    public int? PresionDiastolica { get; init; }
    public int? SaturacionOxigeno { get; init; }
}

public sealed record NotaEnfermeriaResponse
{
    public int Id { get; init; }
    public DateTime FechaHora { get; init; }
    public string Nota { get; init; } = string.Empty;
    public decimal? Temperatura { get; init; }
    public int? FrecuenciaCardiaca { get; init; }
    public int? FrecuenciaRespiratoria { get; init; }
    public int? PresionSistolica { get; init; }
    public int? PresionDiastolica { get; init; }
    public int? SaturacionOxigeno { get; init; }
    public string? CreadoPor { get; init; }
}

public sealed record InternacionResponse : AuditableResponse
{
    public int Id { get; init; }
    public string Numero { get; init; } = string.Empty;
    public int? EmergenciaId { get; init; }

    /// <summary>Importe de insumos usados que todavía no se pagó en Caja.</summary>
    public decimal InsumosPendientesCobro { get; init; }
    public int? AdmisionId { get; init; }
    public string? AdmisionNumero { get; init; }
    public int PacienteId { get; init; }
    public string PacienteNombre { get; init; } = string.Empty;
    public string NumeroHistoriaClinica { get; init; } = string.Empty;
    public int CamaId { get; init; }
    public string CamaCodigo { get; init; } = string.Empty;
    public string? CamaUbicacion { get; init; }
    public DateTime FechaIngreso { get; init; }
    public string MotivoIngreso { get; init; } = string.Empty;
    public string? Diagnostico { get; init; }
    public EstadoInternacion Estado { get; init; }
    public DateTime? FechaAlta { get; init; }
    public string? MotivoAlta { get; init; }
    public IReadOnlyCollection<NotaEnfermeriaResponse> Notas { get; init; } = [];
}
