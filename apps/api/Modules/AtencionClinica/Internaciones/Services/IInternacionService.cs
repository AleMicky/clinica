using Clinica.Api.Modules.AtencionClinica.Internaciones.Dtos;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.AtencionClinica.Internaciones.Services;

public interface IInternacionService
{
    Task<IReadOnlyCollection<CamaResponse>> ListarCamasAsync(EstadoCama? estado, CancellationToken ct = default);
    Task<CamaResponse> CrearCamaAsync(CamaRequest request, CancellationToken ct = default);
    Task<CamaResponse> ActualizarCamaAsync(int id, CamaRequest request, CancellationToken ct = default);

    Task<PagedResult<InternacionResponse>> ListarAsync(
        PaginationRequest pagination, string? search, EstadoInternacion? estado, CancellationToken ct = default);
    Task<InternacionResponse> ObtenerAsync(int id, CancellationToken ct = default);
    Task<InternacionResponse> IngresarAsync(IngresarInternacionRequest request, CancellationToken ct = default);
    /// <summary>Ingresa al paciente de una emergencia; se une a la transacción abierta si la hay.</summary>
    Task<InternacionResponse> IngresarDesdeEmergenciaAsync(
        int emergenciaId, int pacienteId, int? admisionId, int camaId, string motivoIngreso,
        CancellationToken ct = default);
    Task<InternacionResponse> TrasladarAsync(int id, TrasladarInternacionRequest request, CancellationToken ct = default);
    Task<InternacionResponse> DarAltaAsync(int id, AltaInternacionRequest request, CancellationToken ct = default);
    Task<InternacionResponse> AgregarNotaAsync(int id, NotaEnfermeriaRequest request, CancellationToken ct = default);
}
