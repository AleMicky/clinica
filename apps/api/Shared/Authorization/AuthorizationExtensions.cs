using Clinica.Api.Shared.Extensions;
using Microsoft.AspNetCore.Authorization;

namespace Clinica.Api.Shared.Authorization;

public static class AuthorizationExtensions
{
    public static IServiceCollection AddAppAuthorization(
        this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Administrador, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(context => context.User.IsAdministrador()));

        services.AddSingleton<IAuthorizationPolicyProvider, MenuAccessPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, MenuAccessHandler>();

        return services;
    }
}
