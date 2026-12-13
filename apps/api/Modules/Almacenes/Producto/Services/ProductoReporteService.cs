using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Excel;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.Almacenes.Producto.Services;

/// <summary>Exportación del catálogo de productos a Excel.</summary>
public sealed class ProductoReporteService(
    ProductoConsulta consulta,
    ICurrentUserService currentUserService,
    IExcelReportGenerator excelReportGenerator)
{
    public async Task<byte[]> ExportarExcelAsync(
        int? categoriaProductoId,
        int? marcaId,
        int? proveedorId,
        int? unidadMedidaId,
        string? categoriaUnidadMedida,
        bool? controlaVencimiento,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var query = consulta.Filtrar(
            categoriaProductoId, marcaId, proveedorId, unidadMedidaId,
            categoriaUnidadMedida, controlaVencimiento, search);

        var productos = await query
            .OrderBy(x => x.Nombre)
            .Include(x => x.CategoriaProducto)
            .Include(x => x.Marca)
            .Include(x => x.UnidadMedida)
            .Include(x => x.Proveedor)
            .ToListAsync(cancellationToken);

        var options = new ExcelReportOptions
        {
            Title = "Reporte de Catálogo de Productos e Insumos",
            Subtitle = "Almacenes & Logística - Gestión Integral de Inventario",
            SheetName = "Productos",
            HeaderColor = "#059669", // Emerald
            GeneratedBy = currentUserService.UserId?.ToString()
        };

        return excelReportGenerator.Generate(options, productos, builder =>
        {
            builder.AddColumn("Código", x => x.Codigo, ExcelColumnAlignment.Center);
            builder.AddColumn("Nombre del Producto", x => x.Nombre);
            builder.AddColumn("Descripción", x => x.Descripcion ?? string.Empty);
            builder.AddColumn("Categoría", x => x.CategoriaProducto?.Nombre ?? "Sin categoría");
            builder.AddColumn("Marca", x => x.Marca?.Nombre ?? "Sin marca");
            builder.AddColumn("Catálogo / Grupo U.M.", x => x.UnidadMedida?.Categoria ?? string.Empty);
            builder.AddColumn("Unidad Medida", x => x.UnidadMedida?.Nombre ?? string.Empty);
            builder.AddColumn("Símbolo", x => x.UnidadMedida?.Simbolo ?? string.Empty, ExcelColumnAlignment.Center);
            builder.AddColumn("Proveedor", x => x.Proveedor?.RazonSocial ?? "Sin proveedor");
            builder.AddColumn("Cód. Proveedor", x => x.Proveedor?.Codigo ?? string.Empty, ExcelColumnAlignment.Center);
            builder.AddBooleanColumn("Controla Venc.", x => x.ControlaVencimiento, trueText: "SÍ", falseText: "NO");
            builder.AddNumberColumn("Precio Venta", x => x.PrecioVenta, "#,##0.00");
            builder.AddNumberColumn("% Venta", x => x.PorcentajeVenta, "#,##0.00");
            builder.AddNumberColumn("Stock Mínimo", x => x.StockMinimo, "#,##0.00");
            builder.AddNumberColumn("Stock Máximo", x => x.StockMaximo, "#,##0.00");
            builder.AddBooleanColumn("Estado", x => x.Activo, trueText: "Activo", falseText: "Inactivo");
        });
    }
}
