using Clinica.Api.Shared.Exceptions;

namespace Clinica.Api.Shared.Validation;

/// <summary>
/// Lee un enum recibido por querystring sin distinguir mayúsculas: el binding por defecto de minimal API
/// exige la capitalización exacta del enum, pero la API serializa los enums en camelCase y los clientes
/// reenvían ese mismo valor (p. ej. "enEspera"). También acepta el valor numérico.
/// </summary>
public static class EnumQuery
{
    public static T? Parse<T>(string? value) where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        if (Enum.TryParse<T>(value.Trim(), ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
            return parsed;

        throw new BusinessException(
            $"El valor '{value}' no es válido. Valores permitidos: {string.Join(", ", Enum.GetNames<T>())}.");
    }
}
