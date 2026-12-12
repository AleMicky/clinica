using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;

public sealed class NotaEnfermeria : AuditableEntity
{
    public int InternacionId { get; set; }
    public Internacion Internacion { get; set; } = null!;

    public DateTime FechaHora { get; set; }
    public string Nota { get; set; } = string.Empty;

    public decimal? Temperatura { get; set; }
    public int? FrecuenciaCardiaca { get; set; }
    public int? FrecuenciaRespiratoria { get; set; }
    public int? PresionSistolica { get; set; }
    public int? PresionDiastolica { get; set; }
    public int? SaturacionOxigeno { get; set; }
}
