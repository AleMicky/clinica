using System.Security.Claims;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Constants;
using Clinica.Api.Shared.Extensions;

namespace Clinica.Api.Shared;

public sealed class CurrentUserService(IHttpContextAccessor accessor)
    : ICurrentUserService
{
    private ClaimsPrincipal? User =>
        accessor.HttpContext?.User;

    public bool IsAuthenticated =>
        User?.Identity?.IsAuthenticated == true;

    public int? UserId
    {
        get
        {
            var value = User?.FindFirstValue(
                ClaimTypes.NameIdentifier);

            return int.TryParse(value, out var id)
                ? id
                : null;
        }
    }

    public string? UserName
    {
        get
        {
            if (!IsAuthenticated)
                return null;

            return User?.FindFirstValue(ClaimTypes.Name)
                   ?? User?.FindFirstValue("unique_name")
                   ?? User?.FindFirstValue(ClaimTypes.NameIdentifier);
        }
    }

    public bool IsAdministrador =>
        User?.IsAdministrador() == true;

    public bool IsAdministradorCaja =>
        IsAdministrador || RolNombres.VisionGlobalCaja.Any(IsInRole);

    public bool IsInRole(string role)
    {
        return User?.IsInRole(role) == true;
    }
}