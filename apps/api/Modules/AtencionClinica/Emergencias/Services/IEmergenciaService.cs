using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Services;

public interface IEmergenciaService
{
    /// <summary>Con <paramref name="soloActivas"/> devuelve la cola (en espera o en atención) por prioridad y llegada.</summary>
    Task<PagedResult<EmergenciaResponse>> ListarAsync(
        PaginationRequest pagination, string? search, EstadoEmergencia? estado, bool soloActivas,
        CancellationToken ct = default, DateOnly? fechaDesde = null, DateOnly? fechaHasta = null);

    Task<EmergenciaResponse> ObtenerAsync(int id, CancellationToken ct = default);
    Task<EmergenciaResponse> RegistrarAsync(RegistrarEmergenciaRequest request, CancellationToken ct = default);
    Task<EmergenciaResponse> IniciarAtencionAsync(int id, CancellationToken ct = default);
    Task<EmergenciaResponse> CerrarAsync(int id, CerrarEmergenciaRequest request, CancellationToken ct = default);
}
