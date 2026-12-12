using System.Security.Claims;
using Clinica.Api.Shared.Constants;

namespace Clinica.Api.Shared.Extensions;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Indica si el usuario tiene un rol de administrador total (sin distinguir mayúsculas).
    /// </summary>
    public static bool IsAdministrador(this ClaimsPrincipal user)
    {
        return user.FindAll(ClaimTypes.Role)
            .Any(claim => RolNombres.Administradores.Contains(
                claim.Value,
                StringComparer.OrdinalIgnoreCase));
    }

    public static int GetUserId(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(
                        ClaimTypes.NameIdentifier)
                    ?? user.FindFirstValue("sub");

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new UnauthorizedAccessException("No se pudo determinar el usuario autenticado.");
        }

        if (!int.TryParse(value, out var usuarioId))
        {
            throw new UnauthorizedAccessException("El identificador del usuario no es válido.");
        }

        return usuarioId;
    }
}