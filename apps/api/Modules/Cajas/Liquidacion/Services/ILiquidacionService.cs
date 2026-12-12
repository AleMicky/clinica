using Clinica.Api.Modules.Cajas.Liquidacion.Dtos;
using Clinica.Api.Modules.Cajas.Liquidacion.Entity;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Cajas.Liquidacion.Services;

public interface ILiquidacionService
{
    Task<PagedResult<LiquidacionResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        EstadoLiquidacion? estado,
        CancellationToken cancellationToken = default);

    Task<LiquidacionResponse> ObtenerAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<TurnoPorLiquidarResponse>> ListarTurnosPorLiquidarAsync(
        CancellationToken cancellationToken = default);

    Task<LiquidacionResponse> CrearAsync(CrearLiquidacionRequest request, CancellationToken cancellationToken = default);

    Task<LiquidacionResponse> LiquidarAsync(
        int id, ConfirmarLiquidacionRequest request, CancellationToken cancellationToken = default);

    Task<LiquidacionResponse> AnularAsync(
        int id, AnularLiquidacionRequest request, CancellationToken cancellationToken = default);
}
