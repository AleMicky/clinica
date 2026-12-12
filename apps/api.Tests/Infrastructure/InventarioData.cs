using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.Almacen.Entity;
using Clinica.Api.Modules.Almacenes.Producto.Entity;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Entity;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Enums;

namespace Clinica.Api.Tests.Infrastructure;

/// <summary>Datos mínimos de inventario para las pruebas.</summary>
public sealed record InventarioData(
    int AlmacenId,
    int ProductoId,
    int TipoEntradaId,
    int TipoSalidaId)
{
    public static async Task<InventarioData> CrearAsync(AppDbContext db)
    {
        var almacen = new Almacen { Codigo = "ALM-01", Nombre = "Almacén central" };
        var producto = new Producto
        {
            Codigo = "PROD-01",
            Nombre = "Paracetamol 500 mg",
            CategoriaProductoId = 1,
            UnidadMedidaId = 1
        };
        var entrada = new TipoMovimientoInventario
        {
            Codigo = "ENT", Nombre = "Entrada", Naturaleza = NaturalezaMovimiento.Entrada
        };
        var salida = new TipoMovimientoInventario
        {
            Codigo = "SAL", Nombre = "Salida", Naturaleza = NaturalezaMovimiento.Salida
        };

        db.AddRange(almacen, producto, entrada, salida);
        await db.SaveChangesAsync();

        return new InventarioData(almacen.Id, producto.Id, entrada.Id, salida.Id);
    }
}
