using Clinica.Api.Modules.Seguridad.Usuarios.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Seguridad.Usuarios.Services;

public interface IUsuarioService
{
    Task<PagedResult<UsuarioResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken);

    Task<UsuarioResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken);

    Task<UsuarioResponse> CrearAsync(
        CreateUsuarioRequest request,
        CancellationToken cancellationToken = default);

    Task<UsuarioResponse> ActualizarAsync(
        int id,
        UpdateUsuarioRequest request,
        CancellationToken cancellationToken);

    Task EliminarAsync(
        int id,
        CancellationToken cancellationToken);
}
