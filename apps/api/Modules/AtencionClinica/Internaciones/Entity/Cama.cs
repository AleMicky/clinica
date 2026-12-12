using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;

public enum EstadoCama
{
    Disponible = 1,
    Ocupada = 2,
    Mantenimiento = 3
}

public sealed class Cama : AuditableEntity
{
    public string Codigo { get; set; } = string.Empty;

    /// <summary>Piso, sala o servicio donde está la cama.</summary>
    public string? Ubicacion { get; set; }

    public EstadoCama Estado { get; set; } = EstadoCama.Disponible;
}
