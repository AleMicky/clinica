using Clinica.Api.Shared.Extensions;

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

        return services;
    }
}
