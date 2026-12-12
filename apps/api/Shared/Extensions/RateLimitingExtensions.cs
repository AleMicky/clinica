using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

namespace Clinica.Api.Shared.Extensions;

public static class RateLimitingExtensions
{
    public const string LoginPolicy = "login";

    public static IServiceCollection AddAppRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Intentos de login por IP de origen. El bloqueo por cuenta (Identity Lockout) cubre
            // los ataques repartidos entre muchas IP.
            options.AddPolicy(LoginPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));

            options.OnRejected = async (context, token) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.HttpContext.Response.WriteAsJsonAsync(new
                {
                    title = "Demasiados intentos",
                    detail = "Demasiados intentos de inicio de sesión. Espere un minuto e intente nuevamente.",
                    status = StatusCodes.Status429TooManyRequests
                }, token);
            };
        });

        return services;
    }

    /// <summary>
    /// Detrás de un proxy inverso (nginx) la IP real y el esquema llegan en X-Forwarded-*.
    /// Solo se activa con <c>ForwardedHeaders:Enabled=true</c>, porque confiar en esas cabeceras
    /// cuando la API es accesible directamente permitiría falsear la IP.
    /// </summary>
    public static WebApplication UseAppForwardedHeaders(this WebApplication app)
    {
        if (!app.Configuration.GetValue("ForwardedHeaders:Enabled", false))
            return app;

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
        };

        // El proxy está en la red interna de Docker: se confía en él.
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();

        app.UseForwardedHeaders(options);

        return app;
    }
}
