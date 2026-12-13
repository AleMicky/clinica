using Clinica.Api.Modules.AtencionClinica.CargosInsumo.Dtos;
using Clinica.Api.Modules.Farmacia.Dispensacion.Dtos;

namespace Clinica.Api.Modules.AtencionClinica.CargosInsumo.Services;

public interface ICargoInsumoService
{
    Task<IReadOnlyCollection<CargoInsumoResponse>> ListarPorEmergenciaAsync(int emergenciaId, CancellationToken ct = default);
    Task<IReadOnlyCollection<CargoInsumoResponse>> ListarPorInternacionAsync(int internacionId, CancellationToken ct = default);

    /// <summary>Registra los insumos de una emergencia en atención: descuenta el stock y genera el cobro en Caja.</summary>
    Task<CargoInsumoResponse> RegistrarEnEmergenciaAsync(int emergenciaId, RegistrarCargoInsumoRequest request, CancellationToken ct = default);

    /// <summary>Registra los insumos de una internación activa.</summary>
    Task<CargoInsumoResponse> RegistrarEnInternacionAsync(int internacionId, RegistrarCargoInsumoRequest request, CancellationToken ct = default);

    /// <summary>Genera el cobro en Caja si el cargo quedó sin cobro (p. ej. no había turno abierto).</summary>
    Task<CargoInsumoResponse> EnviarACajaAsync(int id, CancellationToken ct = default);

    /// <summary>Anula un cargo no pagado: devuelve el stock y anula el cobro pendiente.</summary>
    Task<CargoInsumoResponse> AnularAsync(int id, AnularCargoInsumoRequest request, CancellationToken ct = default);

    /// <summary>Productos con stock del almacén de urgencias ("emergencia") o de hospitalización ("internacion").</summary>
    Task<List<MedicamentoStockResponse>> ListarStockAsync(string origen, string? search, CancellationToken ct = default);

    /// <summary>Total pendiente de cobro por emergencia/internación (para las tarjetas).</summary>
    Task<decimal> PendienteDeCobroAsync(int? emergenciaId, int? internacionId, CancellationToken ct = default);
}
