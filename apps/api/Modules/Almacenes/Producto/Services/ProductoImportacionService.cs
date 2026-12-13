using Clinica.Api.Data;
using Clinica.Api.Shared.Excel;
using Microsoft.EntityFrameworkCore;
using static Clinica.Api.Modules.Almacenes.Producto.Services.ProductoImportacionTexto;
using static Clinica.Api.Modules.Almacenes.Producto.Services.CatalogosImportacion;
using PartidaInventarioEntity = Clinica.Api.Modules.Almacenes.PartidaInventario.Entity.PartidaInventario;
using ProductoEntity = Clinica.Api.Modules.Almacenes.Producto.Entity.Producto;

namespace Clinica.Api.Modules.Almacenes.Producto.Services;

public sealed class ProductoImportacionService(
    AppDbContext dbContext,
    IExcelReader excelReader
) : IProductoImportacionService
{
    public async Task<ExcelImportResult> ImportarAsync(
        Stream archivo,
        CancellationToken cancellationToken = default)
    {
        var filas = excelReader.Read(archivo);

        var resultado = new ExcelImportResult
        {
            Total = filas.Count
        };

        if (filas.Count == 0)
        {
            resultado.Errors.Add(new ExcelImportError
            {
                Row = 0,
                Column = null,
                Value = null,
                Message = "El archivo Excel no contiene registros."
            });

            return resultado;
        }

        ValidarColumnas(filas, resultado);

        if (resultado.Errors.Count > 0)
            return resultado;

        // 1. Cargar catálogos activos para mapeo en memoria
        var categorias = await dbContext.CategoriasProducto
            .AsNoTracking()
            .Where(x => x.Activo)
            .ToListAsync(cancellationToken);

        var marcas = await dbContext.Marcas
            .AsNoTracking()
            .Where(x => x.Activo)
            .ToListAsync(cancellationToken);

        var proveedores = await dbContext.Proveedores
            .AsNoTracking()
            .Where(x => x.Activo)
            .ToListAsync(cancellationToken);

        var unidadesMedida = await dbContext.UnidadesMedida
            .AsNoTracking()
            .Where(x => x.Activo)
            .ToListAsync(cancellationToken);

        var categoriasMap = ConstruirCategoriasMap(categorias);
        var marcasMap = ConstruirMarcasMap(marcas);
        var proveedoresMap = ConstruirProveedoresMap(proveedores);
        var unidadesMap = ConstruirUnidadesMap(unidadesMedida);

        // 2. Extraer códigos de productos del Excel
        var codigosExcel = filas
            .Select(x => NormalizarCodigo(x.Get("CODIGO")))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // 3. Consultar productos existentes en BD por código
        var productosExistentesDb = await dbContext.Productos
            .AsNoTracking()
            .Where(x => codigosExcel.Contains(x.Codigo))
            .ToListAsync(cancellationToken);

        var productosExistentesMap = productosExistentesDb
            .ToDictionary(x => x.Codigo, x => x, StringComparer.OrdinalIgnoreCase);

        // 3.1 Consultar productos existentes en BD por combinación de atributos (Nombre, Marca, Unidad de Medida, Proveedor)
        // para prevenir duplicación de productos físicos bajo diferentes códigos
        var productosAtributosDb = await dbContext.Productos
            .AsNoTracking()
            .Where(x => x.Activo)
            .Select(x => new
            {
                x.Id,
                x.Codigo,
                x.Nombre,
                x.MarcaId,
                x.UnidadMedidaId,
                x.ProveedorId
            })
            .ToListAsync(cancellationToken);

        var productosPorAtributosDbMap = new Dictionary<string, (int Id, string Codigo)>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in productosAtributosDb)
        {
            var clave = GenerarClaveAtributosProducto(p.Nombre, p.MarcaId, p.UnidadMedidaId, p.ProveedorId);
            productosPorAtributosDbMap.TryAdd(clave, (p.Id, p.Codigo));
        }

        // 4. Consultar partidas de inventario existentes en BD para los productos existentes
        var productosExistentesIds = productosExistentesDb.Select(x => x.Id).ToList();
        var partidasExistentesDb = await dbContext.PartidasInventario
            .AsNoTracking()
            .Where(x => productosExistentesIds.Contains(x.ProductoId) && x.NumeroPartida != null && x.Activo)
            .Select(x => new { x.Id, x.ProductoId, x.NumeroPartida })
            .ToListAsync(cancellationToken);

        var partidasExistentesDbSet = partidasExistentesDb
            .Select(x => $"{x.ProductoId}|{x.NumeroPartida!.ToUpperInvariant()}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var partidasExistentesDbMap = partidasExistentesDb
            .ToDictionary(x => $"{x.ProductoId}|{x.NumeroPartida!.ToUpperInvariant()}", x => x.Id, StringComparer.OrdinalIgnoreCase);

        // 5. Estructuras para seguimiento en memoria durante el procesamiento
        var productosNuevosMap = new Dictionary<string, ProductoEntity>(StringComparer.OrdinalIgnoreCase);
        var productosNuevosPorAtributosMap = new Dictionary<string, (int Fila, string Codigo)>(StringComparer.OrdinalIgnoreCase);
        var partidasNuevas = new List<PartidaInventarioEntity>();
        var partidasProcesadasPorProducto = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var catalogos = new CatalogosImportacion(categoriasMap, marcasMap, proveedoresMap, unidadesMap);
        var contexto = new ContextoImportacion
        {
            ProductosNuevos = productosNuevosMap,
            ProductosNuevosPorAtributos = productosNuevosPorAtributosMap,
            PartidasNuevas = partidasNuevas,
            ProductosExistentes = productosExistentesMap,
            ProductosPorAtributosDb = productosPorAtributosDbMap,
            PartidasExistentesDb = partidasExistentesDbSet,
            PartidasExistentesDbMap = partidasExistentesDbMap,
            PartidasProcesadasPorProducto = partidasProcesadasPorProducto
        };

        foreach (var fila in filas)
        {
            var datos = FilaProducto.Validar(fila, catalogos, resultado);
            if (datos is null)
                continue;

            RegistrarFila(fila, datos, contexto, resultado);
        }

        if (productosNuevosMap.Count == 0 &&
            partidasNuevas.Count == 0 &&
            !dbContext.ChangeTracker.HasChanges())
        {
            return resultado;
        }

        // 6. Persistir entidades
        if (productosNuevosMap.Count > 0)
        {
            await dbContext.Productos.AddRangeAsync(productosNuevosMap.Values, cancellationToken);
        }

        if (partidasNuevas.Count > 0)
        {
            await dbContext.PartidasInventario.AddRangeAsync(partidasNuevas, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        resultado.Importados = productosNuevosMap.Count > 0
            ? productosNuevosMap.Count
            : partidasNuevas.Count;

        return resultado;
    }

    /// <summary>Estado en memoria durante una importación: lo existente en la base y lo creado por el archivo.</summary>
    private sealed class ContextoImportacion
    {
        public required Dictionary<string, ProductoEntity> ProductosNuevos { get; init; }
        public required Dictionary<string, (int Fila, string Codigo)> ProductosNuevosPorAtributos { get; init; }
        public required List<PartidaInventarioEntity> PartidasNuevas { get; init; }
        public required Dictionary<string, ProductoEntity> ProductosExistentes { get; init; }
        public required Dictionary<string, (int Id, string Codigo)> ProductosPorAtributosDb { get; init; }
        public required HashSet<string> PartidasExistentesDb { get; init; }
        public required Dictionary<string, int> PartidasExistentesDbMap { get; init; }
        public required HashSet<string> PartidasProcesadasPorProducto { get; init; }
    }

    /// <summary>Registra una fila ya validada: crea el producto (o reutiliza el existente) y su partida.</summary>
    private static void RegistrarFila(
        ExcelRow fila,
        FilaProducto datos,
        ContextoImportacion contexto,
        ExcelImportResult resultado)
    {
        var (codigo, nombre, descripcion, categoriaId, marcaId, proveedorId, unidadMedidaId,
            controlaVencimiento, precioVenta, porcentajeVenta, stockMinimo, stockMaximo,
            numeroPartida, fechaVencimiento, costoUnitario, tieneDatosPartida) = datos;

        var productosNuevosMap = contexto.ProductosNuevos;
        var productosNuevosPorAtributosMap = contexto.ProductosNuevosPorAtributos;
        var partidasNuevas = contexto.PartidasNuevas;
        var productosExistentesMap = contexto.ProductosExistentes;
        var productosPorAtributosDbMap = contexto.ProductosPorAtributosDb;
        var partidasExistentesDbMap = contexto.PartidasExistentesDbMap;
        var partidasProcesadasPorProducto = contexto.PartidasProcesadasPorProducto;


        // Gestión del Producto (Nuevo vs Existente en memoria vs Existente en BD)
        ProductoEntity productoEntity;
        var productoYaEnBd = productosExistentesMap.TryGetValue(codigo, out var productoExistenteBd);
        var tieneOperacionAdicional = tieneDatosPartida;

        // Validación de no duplicidad por (Nombre + Marca + Unidad de Medida + Proveedor)
        var claveAtributos = GenerarClaveAtributosProducto(nombre!, marcaId, unidadMedidaId, proveedorId);

        // 1. Validar contra productos activos existentes en Base de Datos
        if (productosPorAtributosDbMap.TryGetValue(claveAtributos, out var prodExistenteDb))
        {
            var esMismoProductoDb = productoYaEnBd && productoExistenteBd != null && prodExistenteDb.Id == productoExistenteBd.Id;
            if (!esMismoProductoDb)
            {
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "NOMBRE",
                    nombre,
                    $"Ya existe un producto registrado en el sistema con el mismo nombre, marca, unidad de medida y proveedor (Código: '{prodExistenteDb.Codigo}').");
                return;
            }
        }

        // 2. Validar contra productos procesados previamente en el mismo archivo Excel
        if (productosNuevosPorAtributosMap.TryGetValue(claveAtributos, out var prodExcelPrevio) &&
            !string.Equals(prodExcelPrevio.Codigo, codigo, StringComparison.OrdinalIgnoreCase))
        {
            AgregarError(
                resultado,
                fila.RowNumber,
                "NOMBRE",
                nombre,
                $"El producto tiene el mismo nombre, marca, unidad de medida y proveedor que el registrado en la fila {prodExcelPrevio.Fila} (Código: '{prodExcelPrevio.Codigo}').");
            return;
        }

        if (productoYaEnBd && productoExistenteBd != null)
        {
            productoEntity = productoExistenteBd;

            // Si el producto ya existe en BD y no viene partida ni stock para agregar, se cuenta como omitido
            if (!tieneOperacionAdicional)
            {
                resultado.Omitidos++;
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "CODIGO",
                    codigo,
                    "Ya existe un producto registrado con este código en la base de datos.");
                return;
            }
        }
        else if (productosNuevosMap.TryGetValue(codigo, out var productoExistenteEnMemoria))
        {
            // Producto ya registrado en una fila anterior del mismo Excel (para agregar múltiples partidas o existencias)
            productoEntity = productoExistenteEnMemoria;

            if (!tieneOperacionAdicional)
            {
                resultado.Omitidos++;
                AgregarError(
                    resultado,
                    fila.RowNumber,
                    "CODIGO",
                    codigo,
                    "El código del producto está repetido en el archivo Excel sin información de nueva partida o stock.");
                return;
            }
        }
        else
        {
            // Nuevo Producto
            productoEntity = new ProductoEntity
            {
                Codigo = codigo,
                Nombre = nombre!,
                Descripcion = descripcion,
                CategoriaProductoId = categoriaId,
                MarcaId = marcaId,
                ProveedorId = proveedorId,
                UnidadMedidaId = unidadMedidaId,
                ControlaVencimiento = controlaVencimiento,
                PrecioVenta = precioVenta,
                PorcentajeVenta = porcentajeVenta,
                StockMinimo = stockMinimo,
                StockMaximo = stockMaximo,
                Activo = true
            };

            productosNuevosMap[codigo] = productoEntity;
            productosNuevosPorAtributosMap[claveAtributos] = (fila.RowNumber, codigo);
        }

        // Gestión de la Partida de Inventario (si aplica)
        PartidaInventarioEntity? partidaEntity = null;
        int? partidaExistenteBdId = null;

        if (tieneDatosPartida)
        {
            if (!string.IsNullOrWhiteSpace(numeroPartida))
            {
                var clavePartidaExcel = $"{codigo}|{numeroPartida}";

                // Duplicado dentro del mismo archivo Excel
                if (!partidasProcesadasPorProducto.Add(clavePartidaExcel))
                {
                    AgregarError(
                        resultado,
                        fila.RowNumber,
                        "NUMERO_PARTIDA",
                        numeroPartida,
                        $"El número de partida '{numeroPartida}' está repetido para este producto en el archivo Excel.");
                    return;
                }

                // Ya existe en BD para este producto
                if (productoYaEnBd && productoExistenteBd != null)
                {
                    var clavePartidaDb = $"{productoExistenteBd.Id}|{numeroPartida}";
                    if (partidasExistentesDbMap.TryGetValue(clavePartidaDb, out var pIdDb))
                    {
                        partidaExistenteBdId = pIdDb;
                    }
                }
            }

            if (!partidaExistenteBdId.HasValue)
            {
                partidaEntity = new PartidaInventarioEntity
                {
                    NumeroPartida = numeroPartida,
                    FechaVencimiento = fechaVencimiento,
                    CostoUnitario = costoUnitario ?? 0,
                    Activo = true
                };

                if (productoYaEnBd && productoExistenteBd != null)
                {
                    partidaEntity.ProductoId = productoExistenteBd.Id;
                }
                else
                {
                    partidaEntity.Producto = productoEntity;
                }

                partidasNuevas.Add(partidaEntity);
            }
        }
    }

    private static void ValidarColumnas(List<ExcelRow> filas, ExcelImportResult resultado)
    {
        if (filas.Count == 0)
            return;

        var primeraFila = filas[0];

        string[] columnasObligatorias =
        [
            "CODIGO",
            "NOMBRE",
            "CATEGORIA",
            "UNIDAD_MEDIDA"
        ];

        foreach (var columna in columnasObligatorias)
        {
            if (primeraFila.Values.ContainsKey(columna))
            {
                continue;
            }

            resultado.Errors.Add(
                new ExcelImportError
                {
                    Row = 1,
                    Column = columna,
                    Value = null,
                    Message = $"No se encontró la columna obligatoria '{columna}' en el Excel."
                });
        }
    }

}
