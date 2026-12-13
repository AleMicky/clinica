using Clinica.Api.Data;
using Clinica.Api.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.Almacenes.Producto.Services;

/// <summary>
/// Baja física de productos: rechaza los que tienen movimientos o compras y elimina en cascada
/// controlada sus existencias y partidas.
/// </summary>
public sealed class ProductoEliminacion(AppDbContext dbContext)
{
    public async Task<int> EliminarAsync(
        List<int> ids,
        CancellationToken cancellationToken)
    {
        var productos = await dbContext.Productos
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);

        if (productos.Count == 0)
        {
            return 0;
        }

        var productosIds = productos.Select(x => x.Id).ToList();

        // 1. Validar que no tengan movimientos o transacciones asociadas
        var idsConMovimientos = await dbContext.MovimientosInventarioDetalles
            .Where(d => productosIds.Contains(d.ProductoId))
            .Select(d => d.ProductoId)
            .Union(dbContext.BajasInventarioDetalles.Where(d => productosIds.Contains(d.ProductoId)).Select(d => d.ProductoId))
            .Union(dbContext.ConsumosInternoDetalles.Where(d => productosIds.Contains(d.ProductoId)).Select(d => d.ProductoId))
            .Union(dbContext.AjustesInventarioDetalles.Where(d => productosIds.Contains(d.ProductoId)).Select(d => d.ProductoId))
            .Union(dbContext.TransferenciasAlmacenDetalles.Where(d => productosIds.Contains(d.ProductoId)).Select(d => d.ProductoId))
            .Union(dbContext.InventariosFisicosDetalles.Where(d => productosIds.Contains(d.ProductoId)).Select(d => d.ProductoId))
            .Union(dbContext.RecepcionesCompraDetalles.Where(d => productosIds.Contains(d.ProductoId)).Select(d => d.ProductoId))
            .Union(dbContext.DevolucionesProveedorDetalles.Where(d => productosIds.Contains(d.ProductoId)).Select(d => d.ProductoId))
            .Union(dbContext.OrdenesCompraDetalles.Where(d => productosIds.Contains(d.ProductoId)).Select(d => d.ProductoId))
            .Union(dbContext.SolicitudesCompraDetalles.Where(d => productosIds.Contains(d.ProductoId)).Select(d => d.ProductoId))
            .Union(dbContext.CotizacionesCompraDetalles.Where(d => productosIds.Contains(d.ProductoId)).Select(d => d.ProductoId))
            .Distinct()
            .ToListAsync(cancellationToken);

        if (idsConMovimientos.Count != 0)
        {
            var productosConMovimientos = productos
                .Where(p => idsConMovimientos.Contains(p.Id))
                .Select(p => $"'{p.Nombre}'")
                .ToList();

            throw new ConflictException(
                $"No se puede eliminar {(productosConMovimientos.Count == 1 ? "el producto" : "los productos")} {string.Join(", ", productosConMovimientos)} porque tiene(n) movimientos de inventario o compras asociados.");
        }

        // 2. Obtener partidas de inventario asociadas
        var partidas = await dbContext.PartidasInventario
            .Where(p => productosIds.Contains(p.ProductoId))
            .ToListAsync(cancellationToken);

        var partidaIds = partidas.Select(p => p.Id).ToList();

        // 3. Obtener existencias asociadas
        var existencias = await dbContext.Existencias
            .Where(e => productosIds.Contains(e.ProductoId))
            .ToListAsync(cancellationToken);

        var existenciaIds = existencias.Select(e => e.Id).ToList();

        // 4. Obtener existencias por partida asociadas
        var existenciasPartidas = await dbContext.ExistenciasPartidas
            .Where(ep => (partidaIds.Count > 0 && partidaIds.Contains(ep.PartidaInventarioId)) ||
                         (existenciaIds.Count > 0 && existenciaIds.Contains(ep.ExistenciaId)))
            .ToListAsync(cancellationToken);

        // 5. Eliminar en cascada controlada: ExistenciasPartidas -> PartidasInventario -> Existencias -> Productos
        if (existenciasPartidas.Count > 0)
        {
            dbContext.ExistenciasPartidas.RemoveRange(existenciasPartidas);
        }

        if (partidas.Count > 0)
        {
            dbContext.PartidasInventario.RemoveRange(partidas);
        }

        if (existencias.Count > 0)
        {
            dbContext.Existencias.RemoveRange(existencias);
        }

        dbContext.Productos.RemoveRange(productos);
        await dbContext.SaveChangesAsync(cancellationToken);

        return productos.Count;
    }
}
