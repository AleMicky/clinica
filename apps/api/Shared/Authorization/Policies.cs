namespace Clinica.Api.Shared.Authorization;

public static class Policies
{
    /// <summary>Solo usuarios con rol de administrador.</summary>
    public const string Administrador = nameof(Administrador);
}
