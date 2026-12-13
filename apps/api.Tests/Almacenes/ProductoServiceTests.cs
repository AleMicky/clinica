using Clinica.Api.Modules.Almacenes.CategoriaProducto.Entity;
using Clinica.Api.Modules.Almacenes.Marca.Entity;
using Clinica.Api.Modules.Almacenes.PartidaInventario.Entity;
using Clinica.Api.Modules.Almacenes.Producto.Dtos;
using Clinica.Api.Modules.Almacenes.Producto.Entity;
using Clinica.Api.Modules.Almacenes.Producto.Services;
using Clinica.Api.Modules.Parametros.UnidadesMedida.Entity;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Almacenes;

/// <summary>
/// Fijan el comportamiento actual del catálogo de productos (consulta, alta, edición y baja)
/// para poder reorganizar el servicio sin cambiar sus reglas.
/// </summary>
public sealed class ProductoServiceTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private sealed record Catalogos(int CategoriaId, int MarcaId, int UnidadId, int UnidadOtraCategoriaId);

    private async Task<Catalogos> CatalogosAsync()
    {
        var categoria = new CategoriaProducto { Codigo = "MED", Nombre = "Medicamentos" };
        var marca = new Marca { Codigo = "GEN", Nombre = "Genfar" };
        var unidad = new UnidadesMedida { Categoria = "Conteo", Codigo = "UND", Nombre = "Unidad", Simbolo = "u" };
        var litro = new UnidadesMedida { Categoria = "Volumen", Codigo = "LT", Nombre = "Litro", Simbolo = "l" };
        _app.Db.AddRange(categoria, marca, unidad, litro);
        await _app.Db.SaveChangesAsync();
        return new Catalogos(categoria.Id, marca.Id, unidad.Id, litro.Id);
    }

    private static CreateProductoRequest Request(Catalogos c, string codigo = "p-001", string nombre = "Paracetamol",
        int? marcaId = null, int? unidadId = null) => new()
    {
        Codigo = codigo,
        Nombre = nombre,
        CategoriaProductoId = c.CategoriaId,
        MarcaId = marcaId,
        UnidadMedidaId = unidadId ?? c.UnidadId
    };

    private IProductoService Service => _app.Get<IProductoService>();

    [Fact]
    public async Task Crear_normaliza_codigo_y_nombre_y_devuelve_los_nombres_de_catalogo()
    {
        var c = await CatalogosAsync();

        var p = await Service.CrearAsync(Request(c, " p-001 ", "  Paracetamol  ", marcaId: c.MarcaId) with
        {
            Descripcion = "  Analgésico ",
            PrecioVenta = 10, StockMinimo = 2, StockMaximo = 9, ControlaVencimiento = true
        });

        Assert.Equal("P-001", p.Codigo);
        Assert.Equal("Paracetamol", p.Nombre);
        Assert.Equal("Analgésico", p.Descripcion);
        Assert.Equal("Medicamentos", p.CategoriaProductoNombre);
        Assert.Equal("Genfar", p.MarcaNombre);
        Assert.Equal("Unidad", p.UnidadMedidaNombre);
        Assert.Equal("Conteo", p.UnidadMedidaCategoria);
        Assert.True(p.ControlaVencimiento);
    }

    [Fact]
    public async Task Crear_rechaza_referencias_inexistentes()
    {
        var c = await CatalogosAsync();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            Service.CrearAsync(Request(c) with { CategoriaProductoId = 999 }));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            Service.CrearAsync(Request(c, marcaId: 999)));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            Service.CrearAsync(Request(c, unidadId: 999)));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            Service.CrearAsync(Request(c) with { ProveedorId = 999 }));
    }

    [Fact]
    public async Task Crear_rechaza_codigo_repetido_sin_distinguir_mayusculas()
    {
        var c = await CatalogosAsync();
        await Service.CrearAsync(Request(c));

        await Assert.ThrowsAsync<ConflictException>(() =>
            Service.CrearAsync(Request(c, codigo: "P-001", nombre: "Otro")));
    }

    [Fact]
    public async Task Crear_rechaza_mismo_nombre_marca_unidad_y_proveedor()
    {
        var c = await CatalogosAsync();
        await Service.CrearAsync(Request(c, "P-001", "Paracetamol"));

        await Assert.ThrowsAsync<ConflictException>(() =>
            Service.CrearAsync(Request(c, "P-002", "  paracetamol ")));
        // Con otra unidad de medida ya es otro producto.
        await Service.CrearAsync(Request(c, "P-003", "Paracetamol", unidadId: c.UnidadOtraCategoriaId));
    }

    [Fact]
    public async Task Crear_rechaza_stock_minimo_mayor_al_maximo()
    {
        var c = await CatalogosAsync();

        await Assert.ThrowsAsync<BusinessException>(() =>
            Service.CrearAsync(Request(c) with { StockMinimo = 10, StockMaximo = 5 }));
    }

    [Fact]
    public async Task Actualizar_cambia_los_datos_incluido_el_control_de_vencimiento()
    {
        var c = await CatalogosAsync();
        var creado = await Service.CrearAsync(Request(c) with { ControlaVencimiento = true });

        var actualizado = await Service.ActualizarAsync(creado.Id, new UpdateProductoRequest
        {
            Codigo = "p-009", Nombre = "Ibuprofeno", CategoriaProductoId = c.CategoriaId,
            UnidadMedidaId = c.UnidadId, ControlaVencimiento = false, PrecioVenta = 7
        });

        Assert.Equal("P-009", actualizado.Codigo);
        Assert.Equal("Ibuprofeno", actualizado.Nombre);
        Assert.Equal(7m, actualizado.PrecioVenta);
        // Sin lotes ni movimientos todavía se puede cambiar.
        Assert.False(actualizado.ControlaVencimiento);
    }

    [Fact]
    public async Task Actualizar_no_cambia_el_control_de_vencimiento_si_el_producto_ya_tiene_lotes()
    {
        var c = await CatalogosAsync();
        var creado = await Service.CrearAsync(Request(c) with { ControlaVencimiento = true });
        _app.Db.PartidasInventario.Add(new PartidaInventario
            { ProductoId = creado.Id, NumeroPartida = "L1", FechaVencimiento = new DateOnly(2030, 1, 1) });
        await _app.Db.SaveChangesAsync();

        UpdateProductoRequest Edicion(bool controla) => new()
        {
            Codigo = "P-001", Nombre = "Paracetamol bis", CategoriaProductoId = c.CategoriaId,
            UnidadMedidaId = c.UnidadId, ControlaVencimiento = controla
        };

        await Assert.ThrowsAsync<ConflictException>(() => Service.ActualizarAsync(creado.Id, Edicion(false)));

        // Editar otros datos sin tocar ese campo sigue permitido.
        var actualizado = await Service.ActualizarAsync(creado.Id, Edicion(true));
        Assert.Equal("Paracetamol bis", actualizado.Nombre);
        Assert.True(actualizado.ControlaVencimiento);
    }

    [Fact]
    public async Task Actualizar_no_cambia_el_control_de_vencimiento_si_el_producto_tiene_movimientos()
    {
        await CatalogosAsync(); // InventarioData referencia categoría 1 y unidad 1
        var data = await InventarioData.CrearAsync(_app.Db);
        _app.Db.MovimientosInventarioDetalles.Add(new Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity
            .MovimientoInventarioDetalle
        {
            MovimientoInventario = new Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity.MovimientoInventario
            {
                Numero = "M-1", AlmacenId = data.AlmacenId, TipoMovimientoInventarioId = data.TipoEntradaId,
                FechaMovimiento = DateTime.UtcNow
            },
            ProductoId = data.ProductoId, Cantidad = 1
        });
        await _app.Db.SaveChangesAsync();
        var producto = await _app.Db.Productos.SingleAsync();

        await Assert.ThrowsAsync<ConflictException>(() => Service.ActualizarAsync(producto.Id,
            new UpdateProductoRequest
            {
                Codigo = producto.Codigo, Nombre = producto.Nombre, CategoriaProductoId = producto.CategoriaProductoId,
                UnidadMedidaId = producto.UnidadMedidaId, ControlaVencimiento = true
            }));
    }

    [Fact]
    public async Task Actualizar_permite_conservar_su_propio_codigo_y_rechaza_el_de_otro()
    {
        var c = await CatalogosAsync();
        var a = await Service.CrearAsync(Request(c, "P-001", "Uno"));
        await Service.CrearAsync(Request(c, "P-002", "Dos"));

        await Service.ActualizarAsync(a.Id, new UpdateProductoRequest
            { Codigo = "P-001", Nombre = "Uno bis", CategoriaProductoId = c.CategoriaId, UnidadMedidaId = c.UnidadId });
        await Assert.ThrowsAsync<ConflictException>(() => Service.ActualizarAsync(a.Id, new UpdateProductoRequest
            { Codigo = "P-002", Nombre = "Uno", CategoriaProductoId = c.CategoriaId, UnidadMedidaId = c.UnidadId }));
        await Assert.ThrowsAsync<NotFoundException>(() => Service.ActualizarAsync(999, new UpdateProductoRequest
            { Codigo = "P-005", Nombre = "X", CategoriaProductoId = c.CategoriaId, UnidadMedidaId = c.UnidadId }));
    }

    [Fact]
    public async Task Listar_filtra_busca_y_pagina_ordenado_por_nombre()
    {
        var c = await CatalogosAsync();
        await Service.CrearAsync(Request(c, "P-001", "Zeta", marcaId: c.MarcaId));
        await Service.CrearAsync(Request(c, "P-002", "Alfa") with { ControlaVencimiento = true });
        await Service.CrearAsync(Request(c, "P-003", "Beta", unidadId: c.UnidadOtraCategoriaId));

        var todos = await Service.ListarAsync(null, null, null, null, null, null, null, new PaginationRequest());
        var porMarca = await Service.ListarAsync(null, c.MarcaId, null, null, null, null, null, new PaginationRequest());
        var porCategoriaUm = await Service.ListarAsync(null, null, null, null, " Volumen ", null, null, new PaginationRequest());
        var vencimiento = await Service.ListarAsync(null, null, null, null, null, true, null, new PaginationRequest());
        var busqueda = await Service.ListarAsync(null, null, null, null, null, null, "Genfar", new PaginationRequest());
        var pagina = await Service.ListarAsync(null, null, null, null, null, null, null,
            new PaginationRequest { Page = 2, PageSize = 2 });

        Assert.Equal(["Alfa", "Beta", "Zeta"], todos.Items.Select(x => x.Nombre).ToArray());
        Assert.Equal(["Zeta"], porMarca.Items.Select(x => x.Nombre).ToArray());
        Assert.Equal(["Beta"], porCategoriaUm.Items.Select(x => x.Nombre).ToArray());
        Assert.Equal(["Alfa"], vencimiento.Items.Select(x => x.Nombre).ToArray());
        Assert.Equal(["Zeta"], busqueda.Items.Select(x => x.Nombre).ToArray());
        Assert.Equal(3, pagina.TotalItems);
        Assert.Equal(["Zeta"], pagina.Items.Select(x => x.Nombre).ToArray());
    }

    [Fact]
    public async Task Listar_y_obtener_informan_el_ultimo_costo_de_las_partidas_activas()
    {
        var c = await CatalogosAsync();
        var p = await Service.CrearAsync(Request(c));
        _app.Db.PartidasInventario.Add(new PartidaInventario
            { ProductoId = p.Id, NumeroPartida = "L1", CostoUnitario = 3m });
        await _app.Db.SaveChangesAsync();

        var obtenido = await Service.ObtenerAsync(p.Id);
        var listado = await Service.ListarAsync(null, null, null, null, null, null, null, new PaginationRequest());

        Assert.Equal(3m, obtenido.UltimoCostoUnitario);
        Assert.Equal(3m, listado.Items.Single().UltimoCostoUnitario);
    }

    [Fact]
    public async Task Obtener_partidas_devuelve_las_activas_y_falla_si_el_producto_no_existe()
    {
        var c = await CatalogosAsync();
        var p = await Service.CrearAsync(Request(c));
        _app.Db.PartidasInventario.AddRange(
            new PartidaInventario { ProductoId = p.Id, NumeroPartida = "L1", CostoUnitario = 1m },
            new PartidaInventario { ProductoId = p.Id, NumeroPartida = "L2", CostoUnitario = 2m, Activo = false });
        await _app.Db.SaveChangesAsync();

        var partidas = await Service.ObtenerPartidasAsync(p.Id);

        Assert.Equal("L1", Assert.Single(partidas).NumeroPartida);
        Assert.Equal("P-001", partidas[0].ProductoCodigo);
        await Assert.ThrowsAsync<NotFoundException>(() => Service.ObtenerPartidasAsync(999));
    }

    [Fact]
    public async Task Exportar_excel_genera_un_archivo_con_los_productos_filtrados()
    {
        var c = await CatalogosAsync();
        await Service.CrearAsync(Request(c));

        var bytes = await Service.ExportarExcelAsync(null, null, null, null, null, null, null);

        Assert.True(bytes.Length > 0);
    }

    [Fact]
    public async Task Eliminar_borra_el_producto_con_sus_partidas_y_existencias()
    {
        var c = await CatalogosAsync();
        var p = await Service.CrearAsync(Request(c));
        _app.Db.PartidasInventario.Add(new PartidaInventario { ProductoId = p.Id, NumeroPartida = "L1" });
        await _app.Db.SaveChangesAsync();

        await Service.EliminarAsync(p.Id);

        Assert.Empty(await _app.Db.Productos.ToListAsync());
        Assert.Empty(await _app.Db.PartidasInventario.ToListAsync());
        await Assert.ThrowsAsync<NotFoundException>(() => Service.EliminarAsync(p.Id));
    }

    [Fact]
    public async Task Eliminar_un_producto_con_movimientos_es_un_conflicto_y_no_borra_nada()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        _app.Db.MovimientosInventarioDetalles.Add(new Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity
            .MovimientoInventarioDetalle
        {
            MovimientoInventario = new Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity.MovimientoInventario
            {
                Numero = "M-1", AlmacenId = data.AlmacenId, TipoMovimientoInventarioId = data.TipoEntradaId,
                FechaMovimiento = DateTime.UtcNow
            },
            ProductoId = data.ProductoId, Cantidad = 1
        });
        await _app.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<ConflictException>(() => Service.EliminarAsync(data.ProductoId));
        Assert.Single(await _app.Db.Productos.ToListAsync());
    }

    [Fact]
    public async Task Eliminar_multiples_devuelve_la_cantidad_borrada_y_cero_si_la_lista_esta_vacia()
    {
        var c = await CatalogosAsync();
        var a = await Service.CrearAsync(Request(c, "P-001", "Uno"));
        var b = await Service.CrearAsync(Request(c, "P-002", "Dos"));

        Assert.Equal(0, await Service.EliminarMultiplesAsync([]));
        Assert.Equal(2, await Service.EliminarMultiplesAsync([a.Id, b.Id, a.Id]));
        Assert.Empty(await _app.Db.Productos.ToListAsync());
    }
}
