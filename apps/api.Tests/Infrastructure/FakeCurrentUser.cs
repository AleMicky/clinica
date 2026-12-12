using Clinica.Api.Shared.Abstractions;

namespace Clinica.Api.Tests.Infrastructure;

/// <summary>Usuario actual configurable para las pruebas.</summary>
public sealed class FakeCurrentUser : ICurrentUserService
{
    public int? UserId { get; set; } = 1;
    public string? UserName { get; set; } = "tester";
    public bool IsAuthenticated { get; set; } = true;
    public bool IsAdministrador { get; set; } = true;
    public bool IsAdministradorCaja { get; set; } = true;

    public HashSet<string> Roles { get; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsInRole(string role) => Roles.Contains(role);
}
