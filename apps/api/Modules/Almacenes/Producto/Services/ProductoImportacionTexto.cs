using System.Globalization;
using Clinica.Api.Shared.Excel;

namespace Clinica.Api.Modules.Almacenes.Producto.Services;

/// <summary>Normalización y lectura de los textos del Excel de importación de productos.</summary>
internal static class ProductoImportacionTexto
{
    internal static string? NormalizarCodigo(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return null;

        return codigo.Trim().ToUpperInvariant();
    }

    internal static string? NormalizarNumeroPartida(string? numeroPartida)
    {
        if (string.IsNullOrWhiteSpace(numeroPartida))
            return null;

        return numeroPartida.Trim().ToUpperInvariant();
    }

    internal static string? NormalizarTexto(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
            return null;

        return valor.Trim();
    }

    internal static string GenerarClaveAtributosProducto(
        string nombre,
        int? marcaId,
        int unidadMedidaId,
        int? proveedorId)
    {
        var nombreLimpio = NormalizarTexto(nombre) ?? string.Empty;
        var nombreNorm = string.Join(" ", nombreLimpio.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .ToUpperInvariant();
        var marcaStr = marcaId.HasValue ? marcaId.Value.ToString() : "SIN_MARCA";
        var umStr = unidadMedidaId.ToString();
        var provStr = proveedorId.HasValue ? proveedorId.Value.ToString() : "SIN_PROVEEDOR";

        return $"{nombreNorm}|{marcaStr}|{umStr}|{provStr}";
    }

    internal static bool ParsearBooleano(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
            return false;

        var normalizado = valor.Trim().ToUpperInvariant();
        return normalizado is "SI" or "S" or "TRUE" or "1" or "VERDADERO" or "YES" or "Y";
    }

    internal static bool TryParseFecha(string valor, out DateOnly? fecha)
    {
        fecha = null;

        string[] formatos =
        [
            "yyyy-MM-dd",
            "dd/MM/yyyy",
            "dd-MM-yyyy",
            "d/M/yyyy",
            "d-M-yyyy",
            "yyyy/MM/dd",
            "MM/dd/yyyy"
        ];

        foreach (var formato in formatos)
        {
            if (DateOnly.TryParseExact(
                    valor,
                    formato,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var fechaResultado))
            {
                fecha = fechaResultado;
                return true;
            }
        }

        if (DateOnly.TryParse(valor, out var fechaGenerica))
        {
            fecha = fechaGenerica;
            return true;
        }

        return false;
    }

    internal static bool TryParseDecimal(string? valor, out decimal resultado)
    {
        resultado = 0;
        if (string.IsNullOrWhiteSpace(valor))
            return false;

        var clean = valor.Trim()
            .Replace("$", "")
            .Replace("Bs.", "")
            .Replace("Bs", "")
            .Replace("€", "")
            .Replace(" ", "");

        if (string.IsNullOrWhiteSpace(clean))
            return false;

        // Si contiene tanto punto como coma, determinar el separador decimal según la última posición
        if (clean.Contains('.') && clean.Contains(','))
        {
            var lastDot = clean.LastIndexOf('.');
            var lastComma = clean.LastIndexOf(',');

            if (lastDot > lastComma)
            {
                // Formato 1,234.56 -> eliminar comas (miles)
                clean = clean.Replace(",", "");
            }
            else
            {
                // Formato 1.234,56 -> eliminar puntos (miles) y cambiar coma por punto
                clean = clean.Replace(".", "").Replace(',', '.');
            }
        }
        else if (clean.Contains(','))
        {
            // Si contiene múltiples comas y ningún punto, son separadores de miles (ej: 1,000,000)
            if (clean.Count(c => c == ',') > 1)
            {
                clean = clean.Replace(",", "");
            }
            else
            {
                // Una sola coma representa el separador decimal (ej: 12,50 o 0,5)
                clean = clean.Replace(',', '.');
            }
        }
        else if (clean.Contains('.'))
        {
            // Si contiene múltiples puntos y ninguna coma, son separadores de miles (ej: 1.000.000)
            if (clean.Count(c => c == '.') > 1)
            {
                clean = clean.Replace(".", "");
            }
        }

        return decimal.TryParse(clean, NumberStyles.Number, CultureInfo.InvariantCulture, out resultado);
    }

    internal static void AgregarError(
        ExcelImportResult resultado,
        int fila,
        string columna,
        string? valor,
        string mensaje)
    {
        resultado.Errors.Add(
            new ExcelImportError
            {
                Row = fila,
                Column = columna,
                Value = valor,
                Message = mensaje
            });
    }
}
