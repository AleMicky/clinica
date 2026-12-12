using Clinica.Api.Modules.Seguridad.Roles.Dtos;
using Clinica.Api.Shared.Pagination;

namespace Clinica.Api.Modules.Seguridad.Roles.Services;

public interface IRolService
{
    Task<PagedResult<RolResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        CancellationToken cancellationToken);

    Task<RolResponse> ObtenerAsync(int id, CancellationToken cancellationToken);

    Task<RolResponse> CrearAsync(CreateRolRequest request, CancellationToken cancellationToken);

    Task<RolResponse> ActualizarAsync(int id, UpdateRolRequest request,
        CancellationToken cancellationToken);

    Task EliminarAsync(
        int id,
        CancellationToken cancellationToken);
}
