using CategoriaProductoEntity = Clinica.Api.Modules.Almacenes.CategoriaProducto.Entity.CategoriaProducto;
using MarcaEntity = Clinica.Api.Modules.Almacenes.Marca.Entity.Marca;
using ProveedorEntity = Clinica.Api.Modules.Compras.Proveedor.Entity.Proveedor;
using UnidadesMedidaEntity = Clinica.Api.Modules.Parametros.UnidadesMedida.Entity.UnidadesMedida;

namespace Clinica.Api.Modules.Almacenes.Producto.Services;

/// <summary>
/// Catálogos activos indexados por código, nombre y variaciones comunes, para resolver los
/// textos del Excel (categoría, marca, proveedor, unidad) a su identificador.
/// </summary>
internal sealed record CatalogosImportacion(
    Dictionary<string, int> Categorias,
    Dictionary<string, int> Marcas,
    Dictionary<string, int> Proveedores,
    Dictionary<string, int> Unidades)
{
    internal static void RegistrarVariaciones(Dictionary<string, int> map, string? valor, int id)
    {
        if (string.IsNullOrWhiteSpace(valor))
            return;

        var limpio = valor.Trim().ToUpperInvariant();
        map[limpio] = id;
        map[limpio.Replace("_", " ")] = id;
        map[limpio.Replace(".", "")] = id;
        map[limpio.Replace(" ", "")] = id;
        map[limpio.Replace(".", " ").Replace("  ", " ").Trim()] = id;
    }

    internal static Dictionary<string, int> ConstruirCategoriasMap(List<CategoriaProductoEntity> categorias)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var cat in categorias)
        {
            RegistrarVariaciones(map, cat.Codigo, cat.Id);
            RegistrarVariaciones(map, cat.Nombre, cat.Id);
        }

        return map;
    }

    internal static Dictionary<string, int> ConstruirMarcasMap(List<MarcaEntity> marcas)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var m in marcas)
        {
            RegistrarVariaciones(map, m.Codigo, m.Id);
            RegistrarVariaciones(map, m.Nombre, m.Id);
        }

        return map;
    }

    internal static Dictionary<string, int> ConstruirProveedoresMap(List<ProveedorEntity> proveedores)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var p in proveedores)
        {
            RegistrarVariaciones(map, p.Codigo, p.Id);
            RegistrarVariaciones(map, p.RazonSocial, p.Id);
            RegistrarVariaciones(map, p.NombreComercial, p.Id);
            RegistrarVariaciones(map, p.Nit, p.Id);
        }

        return map;
    }

    internal static Dictionary<string, int> ConstruirUnidadesMap(List<UnidadesMedidaEntity> unidades)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var u in unidades)
        {
            RegistrarVariaciones(map, u.Codigo, u.Id);
            RegistrarVariaciones(map, u.Simbolo, u.Id);
            RegistrarVariaciones(map, u.Nombre, u.Id);
        }

        return map;
    }
}
