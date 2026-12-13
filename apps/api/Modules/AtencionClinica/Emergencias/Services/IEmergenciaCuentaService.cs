using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Services;

public interface IEmergenciaCuentaService
{
    /// <summary>Detalle de servicios e insumos de la emergencia, con su total y el estado de su cobro.</summary>
    Task<EmergenciaCuentaResponse> ObtenerAsync(int emergenciaId, CancellationToken ct = default);

    /// <summary>
    /// Envía la admisión de la emergencia a venta para cobrarla en Caja. No hace nada si no hay admisión,
    /// si no tiene cargos o si ya se envió. Devuelve true si generó la venta.
    /// </summary>
    Task<bool> FacturarAsync(Emergencia emergencia, CancellationToken ct = default);
}
