using Clinica.Api.Modules.Seguridad.OpcionMenu.Dtos;
using Clinica.Api.Modules.Seguridad.OpcionMenu.Entity;
using System.Security.Claims;

namespace Clinica.Api.Modules.Seguridad.OpcionMenu.Services;

public interface IRolOpcionMenuService
{
    Task<RolOpcionMenuResponse> CrearAsync(int rolId, CreateRolOpcionMenuRequest request,
        CancellationToken cancellationToken = default);

    Task AsignarAsync(int rolId, AsignarRolOpcionMenuRequest request,
        CancellationToken cancellationToken = default);

    Task<RolOpcionesMenuResponse> ObtenerAsync(int rolId, CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<RolOpcionMenuTreeResponse>> ObtenerArbolAsync(
            int rolId,
            CancellationToken cancellationToken = default);

    Task QuitarAsync(
        int rolId,
        int opcionMenuId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<RolOpcionMenuTreeResponse>> ObtenerMenuUsuarioAsync(
            ClaimsPrincipal user,
            CancellationToken cancellationToken = default);
}
