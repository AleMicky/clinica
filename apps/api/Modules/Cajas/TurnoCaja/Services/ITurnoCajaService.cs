using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Cajas.TurnoCaja.Services;

public interface ITurnoCajaService
{
    Task<PagedResult<TurnoCajaResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        int? cajaId = null,
        int? empleadoId = null,
        CancellationToken cancellationToken = default);

    Task<PagedResult<TurnoCajaResponse>> ListarMisTurnosAsync(
        PaginationRequest pagination,
        string? search,
        int? cajaId = null,
        bool? soloPropio = null,
        CancellationToken cancellationToken = default);

    Task<MiSesionTurnoCajaResponse> ObtenerMiSesionAsync(
        CancellationToken cancellationToken = default);

    Task<TurnoCajaResponse> AbrirMiTurnoAsync(
        AbrirMiTurnoCajaRequest request,
        CancellationToken cancellationToken = default);

    Task<TurnoCajaResponse> ObtenerAsync(int id, CancellationToken cancellationToken = default);

    Task<TurnoCajaResponse> CrearAsync(CreateTurnoCajaRequest request,
        CancellationToken cancellationToken = default);

    Task<TurnoCajaResponse> AbrirAsync(AbrirTurnoCajaRequest request,
        CancellationToken cancellationToken = default);

    Task<TurnoCajaResponse> CerrarAsync(
        int id,
        CerrarTurnoCajaRequest request,
        CancellationToken cancellationToken = default);

    Task<TurnoCajaResponse?> ObtenerTurnoAbiertoEmpleadoAsync(int empleadoId,
        CancellationToken cancellationToken = default);

    Task<TurnoCajaResponse?> ObtenerTurnoAbiertoCajaAsync(
        int cajaId,
        CancellationToken cancellationToken = default);

    Task<ResumenCierreTurnoCajaResponse> ObtenerResumenCierreAsync(
    int id,
    CancellationToken cancellationToken = default);

    Task<TurnoCajaResponse> ActualizarAsync(
        int id,
        UpdateTurnoCajaRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(int id, CancellationToken cancellationToken = default);
}
