using System.Security.Claims;
using Clinica.Api.Data;
using Clinica.Api.Shared.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Clinica.Api.Shared.Authorization;

/// <summary>
/// El usuario debe tener, mediante alguno de sus roles, asignada al menos una de las opciones de menú indicadas.
/// Es la misma configuración (<c>RolOpcionMenu</c>) que determina el menú que ve el usuario en la web.
/// Los administradores siempre cumplen el requisito.
/// </summary>
public sealed class MenuAccessRequirement(IReadOnlyCollection<string> codigos) : IAuthorizationRequirement
{
    public IReadOnlyCollection<string> Codigos { get; } = codigos;
}

public static class MenuAccessPolicies
{
    public const string Prefix = "menu:";

    public static string NameFor(IEnumerable<string> codigos) =>
        Prefix + string.Join(',', codigos
            .Select(c => c.Trim().ToUpperInvariant())
            .Distinct()
            .Order());

    public static bool TryParse(string policyName, out string[] codigos)
    {
        codigos = [];

        if (!policyName.StartsWith(Prefix, StringComparison.Ordinal))
            return false;

        codigos = policyName[Prefix.Length..]
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return codigos.Length > 0;
    }
}

/// <summary>Construye bajo demanda las políticas <c>menu:CODIGO1,CODIGO2</c>.</summary>
public sealed class MenuAccessPolicyProvider(IOptions<AuthorizationOptions> options)
    : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (MenuAccessPolicies.TryParse(policyName, out var codigos))
        {
            return new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new MenuAccessRequirement(codigos))
                .Build();
        }

        return await base.GetPolicyAsync(policyName);
    }
}

public sealed class MenuAccessHandler(AppDbContext dbContext)
    : AuthorizationHandler<MenuAccessRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        MenuAccessRequirement requirement)
    {
        var user = context.User;

        if (user.IsAdministrador())
        {
            context.Succeed(requirement);
            return;
        }

        var idValue = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");

        if (!int.TryParse(idValue, out var userId))
            return;

        var codigos = requirement.Codigos;

        var permitido = await dbContext.UserRoles
            .AsNoTracking()
            .Where(ur => ur.UserId == userId)
            .Join(
                dbContext.RolesOpcionesMenu.Where(x =>
                    x.Activo &&
                    x.OpcionMenu.Activo &&
                    codigos.Contains(x.OpcionMenu.Codigo)),
                ur => ur.RoleId,
                rom => rom.RolId,
                (_, rom) => rom.Id)
            .AnyAsync();

        if (permitido)
            context.Succeed(requirement);
    }
}

public static class MenuAccessEndpointExtensions
{
    /// <summary>
    /// Exige acceso por opción de menú. <paramref name="escritura"/> aplica a POST/PUT/PATCH/DELETE;
    /// <paramref name="lectura"/> a GET/HEAD: si es null usa las mismas opciones que la escritura y si es
    /// un arreglo vacío la lectura queda abierta a cualquier usuario autenticado (catálogos de referencia).
    /// </summary>
    public static TBuilder RequireMenuAccess<TBuilder>(
        this TBuilder builder,
        string[] escritura,
        string[]? lectura = null)
        where TBuilder : IEndpointConventionBuilder
    {
        var politicaEscritura = new AuthorizeAttribute(MenuAccessPolicies.NameFor(escritura));
        var politicaLectura = lectura switch
        {
            null => politicaEscritura,
            { Length: 0 } => null,
            _ => new AuthorizeAttribute(MenuAccessPolicies.NameFor(lectura))
        };

        builder.Add(endpoint =>
        {
            var metodos = endpoint.Metadata.OfType<IHttpMethodMetadata>().FirstOrDefault()?.HttpMethods;

            var esLectura = metodos is not null && metodos.All(m =>
                HttpMethods.IsGet(m) || HttpMethods.IsHead(m) || HttpMethods.IsOptions(m));

            var politica = esLectura ? politicaLectura : politicaEscritura;

            if (politica is not null)
                endpoint.Metadata.Add(politica);
        });

        return builder;
    }
}
