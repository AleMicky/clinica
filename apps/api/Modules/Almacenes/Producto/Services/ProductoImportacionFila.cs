using Clinica.Api.Shared.Excel;
using static Clinica.Api.Modules.Almacenes.Producto.Services.ProductoImportacionTexto;

namespace Clinica.Api.Modules.Almacenes.Producto.Services;

/// <summary>Datos de una fila del Excel ya leídos, validados y convertidos a sus tipos.</summary>
internal sealed record FilaProducto(
    string Codigo,
    string Nombre,
    string? Descripcion,
    int CategoriaId,
    int? MarcaId,
    int? ProveedorId,
    int UnidadMedidaId,
    bool ControlaVencimiento,
    decimal PrecioVenta,
    decimal PorcentajeVenta,
    decimal StockMinimo,
    decimal? StockMaximo,
    string? NumeroPartida,
    DateOnly? FechaVencimiento,
    decimal? CostoUnitario,
    bool TieneDatosPartida)
{
    /// <summary>
    /// Lee y valida una fila. Cada problema se agrega a <paramref name="resultado"/> con su columna;
    /// devuelve null si la fila tiene algún error y no debe importarse.
    /// </summary>
    internal static FilaProducto? Validar(
        ExcelRow fila,
        CatalogosImportacion catalogos,
        ExcelImportResult resultado)
    {
        var tieneError = false;

        // Lectura de campos de Producto
        var codigo = NormalizarCodigo(fila.Get("CODIGO"));
        var nombre = NormalizarTexto(fila.Get("NOMBRE"));
        var descripcion = NormalizarTexto(fila.Get("DESCRIPCION"));
        var categoriaTexto = NormalizarTexto(fila.Get("CATEGORIA"));
        var marcaTexto = NormalizarTexto(fila.Get("MARCA"));
        var proveedorTexto = NormalizarTexto(fila.Get("PROVEEDOR"));
        var unidadTexto = NormalizarTexto(fila.Get("UNIDAD_MEDIDA"));
        var precioVentaTexto = NormalizarTexto(fila.Get("PRECIO_VENTA") ?? fila.Get("PRECIO"));
        var porcentajeVentaTexto = NormalizarTexto(fila.Get("PORCENTAJE_VENTA"));
        var controlaVencimientoTexto = NormalizarTexto(fila.Get("CONTROLA_VENCIMIENTO"));
        var stockMinimoTexto = NormalizarTexto(fila.Get("STOCK_MINIMO"));
        var stockMaximoTexto = NormalizarTexto(fila.Get("STOCK_MAXIMO"));

        // Lectura de campos de Partida de Inventario
        var numeroPartida = NormalizarNumeroPartida(fila.Get("NUMERO_PARTIDA") ?? fila.Get("NUMERO_LOTE") ?? fila.Get("PARTIDA"));
        var fechaVencimientoTexto = NormalizarTexto(fila.Get("FECHA_VENCIMIENTO"));
        var costoUnitarioTexto = NormalizarTexto(fila.Get("COSTO_UNITARIO") ?? fila.Get("COSTO"));

        // Validación Producto: Código
        if (string.IsNullOrWhiteSpace(codigo))
        {
            AgregarError(
                resultado,
                fila.RowNumber,
                "CODIGO",
                codigo,
                "El código del producto es obligatorio.");
            tieneError = true;
        }
        else if (codigo.Length > 20)
        {
            AgregarError(
                resultado,
                fila.RowNumber,
                "CODIGO",
                codigo,
                "El código del producto no puede exceder los 20 caracteres.");
            tieneError = true;
        }

        // Validación Producto: Nombre
        if (string.IsNullOrWhiteSpace(nombre))
        {
            AgregarError(
                resultado,
                fila.RowNumber,
                "NOMBRE",
                nombre,
                "El nombre del producto es obligatorio.");
            tieneError = true;
        }
        else if (nombre.Length > 150)
        {
            AgregarError(
                resultado,
                fila.RowNumber,
                "NOMBRE",
                nombre,
                "El nombre del producto no puede exceder los 150 caracteres.");
            tieneError = true;
        }

        // Validación Producto: Descripción (Opcional)
        if (descripcion?.Length > 500)
        {
            AgregarError(
                resultado,
                fila.RowNumber,
                "DESCRIPCION",
                descripcion,
                "La descripción no puede exceder los 500 caracteres.");
            tieneError = true;
        }

        // Validación Producto: Categoría
        var categoriaId = 0;
        if (string.IsNullOrWhiteSpace(categoriaTexto))
        {
            AgregarError(
                resultado,
                fila.RowNumber,
                "CATEGORIA",
                categoriaTexto,
                "La categoría es obligatoria.");
            tieneError = true;
        }
        else if (!catalogos.Categorias.TryGetValue(categoriaTexto.ToUpperInvariant(), out categoriaId))
        {
            AgregarError(
                resultado,
                fila.RowNumber,
                "CATEGORIA",
                categoriaTexto,
                $"No se encontró la categoría '{categoriaTexto}'.");
            tieneError = true;
        }

        // Validación Producto: Marca (Opcional)
        int? marcaId = null;
        if (!string.IsNullOrWhiteSpace(marcaTexto))
        {
            if (catalogos.Marcas.TryGetValue(marcaTexto.ToUpperInvariant(), out var mId))
            {
                marcaId = mId;
            }
            else
            {
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "MARCA",
                    marcaTexto,
                    $"No se encontró la marca '{marcaTexto}'.");
                tieneError = true;
            }
        }

        // Validación Producto: Proveedor (Opcional)
        int? proveedorId = null;
        if (!string.IsNullOrWhiteSpace(proveedorTexto))
        {
            if (catalogos.Proveedores.TryGetValue(proveedorTexto.ToUpperInvariant(), out var pId))
            {
                proveedorId = pId;
            }
            else
            {
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "PROVEEDOR",
                    proveedorTexto,
                    $"No se encontró el proveedor '{proveedorTexto}'.");
                tieneError = true;
            }
        }

        // Validación Producto: Unidad de Medida
        var unidadMedidaId = 0;
        if (string.IsNullOrWhiteSpace(unidadTexto))
        {
            AgregarError(
                resultado,
                fila.RowNumber,
                "UNIDAD_MEDIDA",
                unidadTexto,
                "La unidad de medida es obligatoria.");
            tieneError = true;
        }
        else if (!catalogos.Unidades.TryGetValue(unidadTexto.ToUpperInvariant(), out unidadMedidaId))
        {
            AgregarError(
                resultado,
                fila.RowNumber,
                "UNIDAD_MEDIDA",
                unidadTexto,
                $"No se encontró la unidad de medida '{unidadTexto}'.");
            tieneError = true;
        }

        // Parsing Precio de Venta
        decimal precioVenta = 0;
        if (!string.IsNullOrWhiteSpace(precioVentaTexto))
        {
            if (!TryParseDecimal(precioVentaTexto, out precioVenta))
            {
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "PRECIO_VENTA",
                    precioVentaTexto,
                    "El precio de venta debe ser un número válido.");
                tieneError = true;
            }
            else if (precioVenta < 0)
            {
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "PRECIO_VENTA",
                    precioVentaTexto,
                    "El precio de venta no puede ser negativo.");
                tieneError = true;
            }
        }

        // Parsing Booleans
        var controlaVencimiento = ParsearBooleano(controlaVencimientoTexto);

        // Parsing Stock Mínimo
        decimal stockMinimo = 0;
        if (!string.IsNullOrWhiteSpace(stockMinimoTexto))
        {
            if (!TryParseDecimal(stockMinimoTexto, out stockMinimo))
            {
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "STOCK_MINIMO",
                    stockMinimoTexto,
                    "El stock mínimo debe ser un número válido.");
                tieneError = true;
            }
            else if (stockMinimo < 0)
            {
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "STOCK_MINIMO",
                    stockMinimoTexto,
                    "El stock mínimo no puede ser negativo.");
                tieneError = true;
            }
        }

        // Parsing Stock Máximo
        decimal? stockMaximo = null;
        if (!string.IsNullOrWhiteSpace(stockMaximoTexto))
        {
            if (!TryParseDecimal(stockMaximoTexto, out var parsedMax))
            {
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "STOCK_MAXIMO",
                    stockMaximoTexto,
                    "El stock máximo debe ser un número válido.");
                tieneError = true;
            }
            else if (parsedMax < 0)
            {
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "STOCK_MAXIMO",
                    stockMaximoTexto,
                    "El stock máximo no puede ser negativo.");
                tieneError = true;
            }
            else if (parsedMax < stockMinimo)
            {
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "STOCK_MAXIMO",
                    stockMaximoTexto,
                    "El stock máximo no puede ser menor que el stock mínimo.");
                tieneError = true;
            }
            else
            {
                stockMaximo = parsedMax;
            }
        }

        // Validación Partida de Inventario: Número de Partida (Opcional, max 50)
        if (numeroPartida?.Length > 50)
        {
            AgregarError(
                resultado,
                fila.RowNumber,
                "NUMERO_PARTIDA",
                numeroPartida,
                "El número de partida no puede exceder los 50 caracteres.");
            tieneError = true;
        }

        // Parsing Fecha de Vencimiento de Partida
        DateOnly? fechaVencimiento = null;
        if (!string.IsNullOrWhiteSpace(fechaVencimientoTexto))
        {
            if (!TryParseFecha(fechaVencimientoTexto, out fechaVencimiento))
            {
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "FECHA_VENCIMIENTO",
                    fechaVencimientoTexto,
                    "La fecha de vencimiento no tiene un formato válido (ej: yyyy-MM-dd, dd/MM/yyyy).");
                tieneError = true;
            }
        }

        // Parsing Costo Unitario de Partida
        decimal? costoUnitario = null;
        if (!string.IsNullOrWhiteSpace(costoUnitarioTexto))
        {
            if (!TryParseDecimal(costoUnitarioTexto, out var parsedCosto))
            {
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "COSTO_UNITARIO",
                    costoUnitarioTexto,
                    "El costo unitario debe ser un número válido.");
                tieneError = true;
            }
            else if (parsedCosto < 0)
            {
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "COSTO_UNITARIO",
                    costoUnitarioTexto,
                    "El costo unitario no puede ser negativo.");
                tieneError = true;
            }
            else
            {
                costoUnitario = parsedCosto;
            }
        }

        // Parsing Porcentaje de Venta (si falta, se deriva del costo cuando hay costo y precio)
        decimal porcentajeVenta = 0;
        if (!string.IsNullOrWhiteSpace(porcentajeVentaTexto))
        {
            if (!TryParseDecimal(porcentajeVentaTexto, out porcentajeVenta) ||
                porcentajeVenta < 0 || porcentajeVenta > 10_000m)
            {
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "PORCENTAJE_VENTA",
                    porcentajeVentaTexto,
                    "El porcentaje de venta debe ser un número entre 0 y 10000.");
                tieneError = true;
                porcentajeVenta = 0;
            }
        }
        else if (costoUnitario is > 0 && precioVenta > 0)
        {
            porcentajeVenta = Math.Min(
                10_000m,
                Math.Round((precioVenta / costoUnitario.Value - 1m) * 100m, 2));
            porcentajeVenta = Math.Max(0, porcentajeVenta);
        }

        var tieneDatosPartida = !string.IsNullOrWhiteSpace(numeroPartida) ||
                                fechaVencimiento.HasValue ||
                                costoUnitario.HasValue;

        if (controlaVencimiento && tieneDatosPartida && fechaVencimiento is null)
        {
            AgregarError(
                resultado,
                fila.RowNumber,
                "FECHA_VENCIMIENTO",
                fechaVencimientoTexto,
                "La fecha de vencimiento es obligatoria cuando el producto controla vencimiento y se registra una partida.");
            tieneError = true;
        }

        if (tieneError || string.IsNullOrWhiteSpace(codigo))
            return null;

        return new FilaProducto(
            codigo,
            nombre!,
            descripcion,
            categoriaId,
            marcaId,
            proveedorId,
            unidadMedidaId,
            controlaVencimiento,
            precioVenta,
            porcentajeVenta,
            stockMinimo,
            stockMaximo,
            numeroPartida,
            fechaVencimiento,
            costoUnitario,
            tieneDatosPartida);
    }
}
