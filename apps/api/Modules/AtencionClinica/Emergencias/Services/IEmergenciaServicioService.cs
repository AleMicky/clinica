using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Services;

public interface IEmergenciaServicioService
{
    Task<IReadOnlyList<EmergenciaServicioResponse>> ListarAsync(int emergenciaId, CancellationToken ct = default);

    /// <summary>Registra varios servicios en una sola transacción y los suma a la admisión de la emergencia.</summary>
    Task<IReadOnlyList<EmergenciaServicioResponse>> RegistrarLoteAsync(int emergenciaId, RegistrarEmergenciaServiciosLoteRequest request, CancellationToken ct = default);

    /// <summary>Anula el servicio y lo retira de la admisión (mientras no se haya enviado a caja).</summary>
    Task<EmergenciaServicioResponse> AnularAsync(int emergenciaId, int servicioId, AnularEmergenciaServicioRequest request, CancellationToken ct = default);
}
