using Clinica.Api.Modules.Ventas.Venta.Dtos;
using Clinica.Api.Modules.Ventas.Venta.Entity;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Ventas.Venta.Services;

public interface IVentaDetalleService
{
    Task<PagedResult<VentaDetalleResponse>> ListarAsync(
        int ventaId,
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<VentaDetalleResponse> ObtenerAsync(
        int ventaId,
        int detalleId,
        CancellationToken cancellationToken = default);

    Task<VentaDetalleResponse> CrearAsync(
        int ventaId,
        CreateVentaDetalleRequest request,
        CancellationToken cancellationToken = default);

    Task<VentaDetalleResponse> ActualizarAsync(
        int ventaId,
        int detalleId,
        UpdateVentaDetalleRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int ventaId,
        int detalleId,
        CancellationToken cancellationToken = default);
}
