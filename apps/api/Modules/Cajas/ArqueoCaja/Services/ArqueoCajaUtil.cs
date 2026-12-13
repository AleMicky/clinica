using Clinica.Api.Shared.Exceptions;

namespace Clinica.Api.Modules.Cajas.ArqueoCaja.Services;

/// <summary>Utilidades compartidas por los servicios de arqueo de caja.</summary>
internal static class ArqueoCajaUtil
{
    internal static string? NormalizarOpcional(
        string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }

    internal static decimal Redondear(
        decimal value)
    {
        return decimal.Round(
            value,
            2,
            MidpointRounding.AwayFromZero);
    }

    internal static NotFoundException CreateNotFoundException(
        int id)
    {
        return new NotFoundException(
            "ArqueoCaja",
            id);
    }
}
