using Clinica.Api.Modules.Recepcion.Admision.Dtos;
using Clinica.Api.Modules.Recepcion.Admision.Entity;
using Clinica.Api.Modules.Recepcion.Admision.Enums;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Recepcion.Admision.Services;

public interface IAdmisionService
{
    Task<PagedResult<AdmisionResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        EstadoAdmision? estado = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        int? convenioId = null,
        CancellationToken cancellationToken = default);

    Task<byte[]> ExportarExcelAsync(
        string? search,
        EstadoAdmision? estado = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        int? convenioId = null,
        CancellationToken cancellationToken = default);

    Task<AdmisionMetricsResponse> ObtenerMetricasAsync(
        string? search = null,
        EstadoAdmision? estado = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        int? convenioId = null,
        CancellationToken cancellationToken = default);

    Task<AdmisionResponse> ObtenerAsync(int id, CancellationToken cancellationToken = default);

    Task<AdmisionResponse> CrearAsync(CreateAdmisionRequest request,
        CancellationToken cancellationToken = default);

    Task<AdmisionResponse> ActualizarAsync(int id, UpdateAdmisionRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(int id, CancellationToken cancellationToken = default);

    Task<AdmisionResponse> CambiarEstadoAsync(int id, CambiarEstadoRequest request,
        CancellationToken cancellationToken = default);
}
