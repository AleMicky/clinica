using Clinica.Api.Modules.Parametros.Banco.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Parametros.Banco.Services;

public interface ICuentaBancariaService
{
    Task<PagedResult<CuentaBancariaResponse>> ListarAsync(
        int bancoId,
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken = default);

    Task<CuentaBancariaResponse> ObtenerAsync(
        int bancoId,
        int cuentaId,
        CancellationToken cancellationToken = default);

    Task<CuentaBancariaResponse> CrearAsync(
        int bancoId,
        CreateCuentaBancariaRequest request,
        CancellationToken cancellationToken = default);

    Task<CuentaBancariaResponse> ActualizarAsync(
        int bancoId,
        int cuentaId,
        UpdateCuentaBancariaRequest request,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(
        int bancoId,
        int cuentaId,
        CancellationToken cancellationToken = default);
}
