namespace Clinica.Api.Shared.Extensions;

public static class CorsExtensions
{
    private const string PolicyName = "DefaultCors";

    public static IServiceCollection AddAppCors(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var allowedOrigins = configuration
                                 .GetSection("Cors:AllowedOrigins")
                                 .Get<string[]>()
                             ?? [];

        ValidateOrigins(allowedOrigins);

        services.AddCors(options =>
        {
            options.AddPolicy(PolicyName, policy =>
            {
                policy.WithOrigins(allowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials();
            });
        });

        return services;
    }

    /// <summary>
    /// La autenticación por cookie exige orígenes explícitos: con credenciales no se admite "*".
    /// </summary>
    public static void ValidateOrigins(string[] allowedOrigins)
    {
        if (allowedOrigins.Length == 0 || allowedOrigins.Any(o => string.IsNullOrWhiteSpace(o) || o.Trim() == "*"))
        {
            throw new InvalidOperationException(
                "Cors:AllowedOrigins debe listar los orígenes del frontend (por ejemplo http://localhost:3000); " +
                "no se admite vacío ni '*' porque la sesión viaja en una cookie. " +
                "En producción use la variable Cors__AllowedOrigins__0.");
        }
    }

    public static WebApplication UseAppCors(this WebApplication app)
    {
        app.UseCors(PolicyName);
        return app;
    }
}
