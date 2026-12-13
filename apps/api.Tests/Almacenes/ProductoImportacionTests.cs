using Clinica.Api.Modules.Almacenes.CategoriaProducto.Entity;
using Clinica.Api.Modules.Almacenes.Producto.Entity;
using Clinica.Api.Modules.Almacenes.Producto.Services;
using Clinica.Api.Modules.Parametros.UnidadesMedida.Entity;
using Clinica.Api.Shared.Excel;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Almacenes;

/// <summary>
/// Fijan el comportamiento actual de la importación de productos desde Excel, para poder
/// reorganizar el servicio sin cambiar sus reglas.
/// </summary>
public sealed class ProductoImportacionTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private sealed class FakeExcelReader(List<ExcelRow> filas) : IExcelReader
    {
        public List<ExcelRow> Read(Stream stream, int sheetIndex = 1) => filas;
    }

    private static ExcelRow Fila(int numero, params (string Columna, string Valor)[] valores)
    {
        var fila = new ExcelRow { RowNumber = numero };
        foreach (var (columna, valor) in valores) fila.Values[columna] = valor;
        return fila;
    }

    /// <summary>Fila con las cuatro columnas obligatorias; el resto se añade o sobrescribe.</summary>
    private static ExcelRow FilaValida(int numero, string codigo, string nombre,
        params (string Columna, string Valor)[] extra)
    {
        var valores = new Dictionary<string, string>
        {
            ["CODIGO"] = codigo,
            ["NOMBRE"] = nombre,
            ["CATEGORIA"] = "MEDICAMENTOS",
            ["UNIDAD_MEDIDA"] = "UND"
        };
        foreach (var (columna, valor) in extra) valores[columna] = valor;
        return Fila(numero, valores.Select(x => (x.Key, x.Value)).ToArray());
    }

    private async Task<ExcelImportResult> ImportarAsync(params ExcelRow[] filas)
    {
        _app.Db.CategoriasProducto.Add(new CategoriaProducto { Codigo = "MED", Nombre = "Medicamentos" });
        _app.Db.UnidadesMedida.Add(new UnidadesMedida
            { Categoria = "Conteo", Codigo = "UND", Nombre = "Unidad", Simbolo = "u" });
        await _app.Db.SaveChangesAsync();

        var servicio = new ProductoImportacionService(_app.Db, new FakeExcelReader([.. filas]));
        return await servicio.ImportarAsync(new MemoryStream());
    }

    private static string[] Columnas(ExcelImportResult r) =>
        r.Errors.Select(e => e.Column ?? "").ToArray();

    [Fact]
    public async Task Una_fila_valida_crea_el_producto_con_sus_datos()
    {
        var r = await ImportarAsync(FilaValida(2, "p-001", "Paracetamol 500 mg",
            ("PRECIO_VENTA", "12.50"), ("STOCK_MINIMO", "5"), ("STOCK_MAXIMO", "50"),
            ("DESCRIPCION", "Analgésico")));

        Assert.Empty(r.Errors);
        Assert.Equal(1, r.Importados);
        var producto = await _app.Db.Productos.SingleAsync();
        Assert.Equal("P-001", producto.Codigo);
        Assert.Equal("Paracetamol 500 mg", producto.Nombre);
        Assert.Equal(12.5m, producto.PrecioVenta);
        Assert.Equal(5m, producto.StockMinimo);
        Assert.Equal(50m, producto.StockMaximo);
        Assert.Equal("Analgésico", producto.Descripcion);
        Assert.True(producto.Activo);
    }

    [Fact]
    public async Task Un_archivo_vacio_informa_que_no_hay_registros()
    {
        var r = await ImportarAsync();

        var error = Assert.Single(r.Errors);
        Assert.Contains("no contiene registros", error.Message);
        Assert.Empty(await _app.Db.Productos.ToListAsync());
    }

    [Fact]
    public async Task Faltan_columnas_obligatorias_y_no_se_importa_nada()
    {
        var r = await ImportarAsync(Fila(2, ("CODIGO", "P-001"), ("NOMBRE", "Algo")));

        Assert.Contains("CATEGORIA", Columnas(r));
        Assert.Contains("UNIDAD_MEDIDA", Columnas(r));
        Assert.Empty(await _app.Db.Productos.ToListAsync());
    }

    [Fact]
    public async Task Los_errores_de_una_fila_se_reportan_por_columna_y_no_la_importan()
    {
        var r = await ImportarAsync(
            Fila(2, ("CODIGO", ""), ("NOMBRE", ""), ("CATEGORIA", "INEXISTENTE"), ("UNIDAD_MEDIDA", "XYZ")));

        Assert.Equal(["CODIGO", "NOMBRE", "CATEGORIA", "UNIDAD_MEDIDA"], Columnas(r));
        Assert.All(r.Errors, e => Assert.Equal(2, e.Row));
        Assert.Equal(0, r.Importados);
        Assert.Empty(await _app.Db.Productos.ToListAsync());
    }

    [Fact]
    public async Task Los_numeros_invalidos_y_negativos_se_rechazan()
    {
        var r = await ImportarAsync(
            FilaValida(2, "P-001", "Uno", ("PRECIO_VENTA", "abc")),
            FilaValida(3, "P-002", "Dos", ("STOCK_MINIMO", "-1")),
            FilaValida(4, "P-003", "Tres", ("STOCK_MINIMO", "10"), ("STOCK_MAXIMO", "5")));

        Assert.Equal(["PRECIO_VENTA", "STOCK_MINIMO", "STOCK_MAXIMO"], Columnas(r));
        Assert.Equal([2, 3, 4], r.Errors.Select(e => e.Row).ToArray());
        Assert.Empty(await _app.Db.Productos.ToListAsync());
    }

    [Fact]
    public async Task Los_limites_de_longitud_se_validan()
    {
        var r = await ImportarAsync(
            FilaValida(2, new string('A', 21), "Uno"),
            FilaValida(3, "P-002", new string('N', 151)));

        Assert.Equal(["CODIGO", "NOMBRE"], Columnas(r));
    }

    [Fact]
    public async Task Un_codigo_que_ya_existe_en_la_base_se_cuenta_como_omitido()
    {
        await ImportarAsync(FilaValida(2, "P-001", "Uno"));

        var servicio = new ProductoImportacionService(_app.Db,
            new FakeExcelReader([FilaValida(2, "P-001", "Uno otra vez")]));
        var r = await servicio.ImportarAsync(new MemoryStream());

        Assert.Equal(1, r.Omitidos);
        Assert.Equal(["CODIGO"], Columnas(r));
        Assert.Single(await _app.Db.Productos.ToListAsync());
    }

    [Fact]
    public async Task El_mismo_nombre_marca_unidad_y_proveedor_con_otro_codigo_es_duplicado()
    {
        var r = await ImportarAsync(
            FilaValida(2, "P-001", "Paracetamol"),
            FilaValida(3, "P-002", "Paracetamol"));

        Assert.Equal(["NOMBRE"], Columnas(r));
        Assert.Equal(3, r.Errors.Single().Row);
        Assert.Contains("fila 2", r.Errors.Single().Message);
        Assert.Equal("P-001", (await _app.Db.Productos.SingleAsync()).Codigo);
    }

    [Fact]
    public async Task El_mismo_codigo_repetido_con_partidas_agrega_varias_partidas_al_mismo_producto()
    {
        var r = await ImportarAsync(
            FilaValida(2, "P-001", "Uno", ("NUMERO_PARTIDA", "L1"), ("COSTO_UNITARIO", "3")),
            FilaValida(3, "P-001", "Uno", ("NUMERO_PARTIDA", "L2"), ("COSTO_UNITARIO", "4")));

        Assert.Empty(r.Errors);
        Assert.Single(await _app.Db.Productos.ToListAsync());
        var partidas = await _app.Db.PartidasInventario.OrderBy(x => x.NumeroPartida).ToListAsync();
        Assert.Equal(["L1", "L2"], partidas.Select(p => p.NumeroPartida!).ToArray());
        Assert.Equal([3m, 4m], partidas.Select(p => p.CostoUnitario).ToArray());
    }

    [Fact]
    public async Task El_mismo_codigo_repetido_sin_partida_se_omite()
    {
        var r = await ImportarAsync(
            FilaValida(2, "P-001", "Uno"),
            FilaValida(3, "P-001", "Uno"));

        Assert.Equal(1, r.Omitidos);
        Assert.Equal(["CODIGO"], Columnas(r));
        Assert.Single(await _app.Db.Productos.ToListAsync());
    }

    [Fact]
    public async Task Un_lote_repetido_para_el_mismo_producto_en_el_archivo_es_error()
    {
        var r = await ImportarAsync(
            FilaValida(2, "P-001", "Uno", ("NUMERO_PARTIDA", "L1")),
            FilaValida(3, "P-001", "Uno", ("NUMERO_PARTIDA", "L1")));

        Assert.Equal(["NUMERO_PARTIDA"], Columnas(r));
        Assert.Single(await _app.Db.PartidasInventario.ToListAsync());
    }

    [Fact]
    public async Task Un_producto_que_controla_vencimiento_exige_la_fecha_en_la_partida()
    {
        var r = await ImportarAsync(
            FilaValida(2, "P-001", "Uno", ("CONTROLA_VENCIMIENTO", "SI"), ("NUMERO_PARTIDA", "L1")));

        Assert.Equal(["FECHA_VENCIMIENTO"], Columnas(r));
        Assert.Empty(await _app.Db.Productos.ToListAsync());
    }

    [Theory]
    [InlineData("2027-03-15")]
    [InlineData("15/03/2027")]
    public async Task La_fecha_de_vencimiento_acepta_los_formatos_habituales(string texto)
    {
        var r = await ImportarAsync(
            FilaValida(2, "P-001", "Uno",
                ("CONTROLA_VENCIMIENTO", "SI"), ("NUMERO_PARTIDA", "L1"), ("FECHA_VENCIMIENTO", texto)));

        Assert.Empty(r.Errors);
        var partida = await _app.Db.PartidasInventario.SingleAsync();
        Assert.Equal(new DateOnly(2027, 3, 15), partida.FechaVencimiento);
        Assert.True((await _app.Db.Productos.SingleAsync()).ControlaVencimiento);
    }

    [Fact]
    public async Task Una_fecha_con_formato_invalido_se_rechaza()
    {
        var r = await ImportarAsync(
            FilaValida(2, "P-001", "Uno", ("NUMERO_PARTIDA", "L1"), ("FECHA_VENCIMIENTO", "mañana")));

        Assert.Equal(["FECHA_VENCIMIENTO"], Columnas(r));
    }

    [Fact]
    public async Task El_porcentaje_de_venta_se_calcula_con_el_precio_y_el_costo_de_la_partida()
    {
        var r = await ImportarAsync(
            FilaValida(2, "P-001", "Uno",
                ("PRECIO_VENTA", "15"), ("NUMERO_PARTIDA", "L1"), ("COSTO_UNITARIO", "10")));

        Assert.Empty(r.Errors);
        Assert.Equal(50m, (await _app.Db.Productos.SingleAsync()).PorcentajeVenta);
    }

    [Fact]
    public async Task Las_columnas_de_catalogo_se_resuelven_por_codigo_o_por_nombre_sin_importar_mayusculas()
    {
        var r = await ImportarAsync(
            FilaValida(2, "P-001", "Uno", ("CATEGORIA", "med"), ("UNIDAD_MEDIDA", "unidad")));

        Assert.Empty(r.Errors);
        Assert.Equal(1, r.Importados);
    }
}
