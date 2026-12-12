namespace Clinica.Api.Shared.Abstractions;

public interface ICurrentUserService
{
    int? UserId { get; }
    string? UserName { get; }
    bool IsAuthenticated { get; }

    bool IsInRole(string role);

    /// <summary>Administrador total del sistema (ADMINISTRADOR o ADMIN).</summary>
    bool IsAdministrador { get; }

    /// <summary>Administrador total o administrador de cajas (ADMIN_CAJA).</summary>
    bool IsAdministradorCaja { get; }
}