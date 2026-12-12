using Clinica.Api.Modules.Ventas.Venta.Dtos;
using Clinica.Api.Modules.Ventas.Venta.Entity;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Ventas.Venta.Services;

public interface IVentaPagadorService
{
    Task<PagedResult<VentaPagadorResponse>> ListarAsync(
        int ventaId,
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<VentaPagadorResponse> ObtenerAsync(
        int ventaId,
        int pagadorId,
        CancellationToken cancellationToken = default);

    Task<VentaPagadorResponse> CrearAsync(
        int ventaId,
        CreateVentaPagadorRequest request,
        CancellationToken cancellationToken = default);

    Task<VentaPagadorResponse> ActualizarAsync(
        int ventaId,
        int pagadorId,
        UpdateVentaPagadorRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int ventaId,
        int pagadorId,
        CancellationToken cancellationToken = default);
}
