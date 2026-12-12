using System.Text;

namespace Clinica.Api.Shared.Jwt;

public static class JwtOptionsValidator
{
    /// <summary>Mínimo para HMAC-SHA256: 256 bits.</summary>
    public const int LongitudMinimaClaveBytes = 32;

    /// <summary>
    /// Falla al arrancar si la configuración JWT es insegura o está incompleta.
    /// La clave nunca debe estar en el repositorio: va en user-secrets (desarrollo)
    /// o en la variable de entorno Jwt__SecretKey (producción).
    /// </summary>
    public static JwtOptions Validate(JwtOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.SecretKey))
        {
            throw new InvalidOperationException(
                "Jwt:SecretKey no está configurada. " +
                "En desarrollo: dotnet user-secrets set \"Jwt:SecretKey\" \"<clave>\" --project apps/api. " +
                "En producción: variable de entorno Jwt__SecretKey (por ejemplo: openssl rand -base64 48).");
        }

        if (Encoding.UTF8.GetByteCount(options.SecretKey) < LongitudMinimaClaveBytes)
        {
            throw new InvalidOperationException(
                $"Jwt:SecretKey es demasiado corta: necesita al menos {LongitudMinimaClaveBytes} bytes.");
        }

        if (string.IsNullOrWhiteSpace(options.Issuer) || string.IsNullOrWhiteSpace(options.Audience))
        {
            throw new InvalidOperationException("Jwt:Issuer y Jwt:Audience son obligatorios.");
        }

        return options;
    }
}
