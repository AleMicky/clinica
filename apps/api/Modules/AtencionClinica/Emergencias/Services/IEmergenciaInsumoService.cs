using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Services;

public interface IEmergenciaInsumoService
{
    Task<IReadOnlyList<EmergenciaInsumoResponse>> ListarAsync(int emergenciaId, CancellationToken ct = default);

    /// <summary>Registra el insumo y descuenta el stock del almacén (movimiento de inventario CONSUMO).</summary>
    Task<EmergenciaInsumoResponse> RegistrarAsync(int emergenciaId, RegistrarEmergenciaInsumoRequest request, CancellationToken ct = default);

    /// <summary>Registra varios insumos en una sola transacción: si uno falla (p. ej. sin stock), no se guarda ninguno.</summary>
    Task<IReadOnlyList<EmergenciaInsumoResponse>> RegistrarLoteAsync(int emergenciaId, RegistrarEmergenciaInsumosLoteRequest request, CancellationToken ct = default);

    /// <summary>Anula el insumo y restituye el stock anulando su movimiento.</summary>
    Task<EmergenciaInsumoResponse> AnularAsync(int emergenciaId, int insumoId, AnularEmergenciaInsumoRequest request, CancellationToken ct = default);
}
