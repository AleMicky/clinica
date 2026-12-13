using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Enums;
using Clinica.Api.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;
using AlmacenEntity = Clinica.Api.Modules.Almacenes.Almacen.Entity.Almacen;
using ProductoEntity = Clinica.Api.Modules.Almacenes.Producto.Entity.Producto;
using TipoMovimientoEntity = Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Entity.TipoMovimientoInventario;

namespace Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;

/// <summary>Validaciones de entrada de un movimiento: encabezado, detalles, lote y vencimiento.</summary>
public sealed class MovimientoInventarioValidacion(AppDbContext dbContext)
{
    public async Task<NaturalezaMovimiento> ValidarEncabezadoAsync(
        int tipoMovimientoInventarioId,
        int almacenId,
        int? idExcluido,
        CancellationToken cancellationToken)
    {
        var naturaleza = await dbContext.TiposMovimientoInventario
            .Where(x => x.Id == tipoMovimientoInventarioId && x.Activo)
            .Select(x => (NaturalezaMovimiento?)x.Naturaleza)
            .FirstOrDefaultAsync(cancellationToken);

        if (naturaleza is null)
        {
            throw new NotFoundException(nameof(TipoMovimientoEntity), tipoMovimientoInventarioId);
        }

        var existeAlmacen = await dbContext.Almacenes
            .AnyAsync(
                x => x.Id == almacenId && x.Activo,
                cancellationToken);

        if (!existeAlmacen)
        {
            throw new NotFoundException(nameof(AlmacenEntity), almacenId);
        }

        return naturaleza.Value;
    }

    /// <summary>
    /// Lote y vencimiento solo existen en entradas. En un producto que controla vencimiento
    /// la entrada manual debe traer la fecha: sin ella FEFO y las alertas no pueden funcionar.
    /// </summary>
    public async Task ValidarLoteVencimientoAsync(
        NaturalezaMovimiento naturaleza,
        IReadOnlyCollection<MovimientoInventarioDetalleRequest> detalles,
        CancellationToken cancellationToken)
    {
        if (naturaleza != NaturalezaMovimiento.Entrada)
        {
            if (detalles.Any(d => !string.IsNullOrWhiteSpace(d.NumeroLote) || d.FechaVencimiento.HasValue))
                throw new BusinessException("El lote y el vencimiento solo aplican a movimientos de entrada.");
            return;
        }

        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var productoIds = detalles.Select(d => d.ProductoId).Distinct().ToList();
        var controlan = await dbContext.Productos
            .Where(p => productoIds.Contains(p.Id) && p.ControlaVencimiento)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        foreach (var detalle in detalles)
        {
            if (detalle.FechaVencimiento is { } vencimiento && vencimiento < hoy)
                throw new BusinessException("No se puede ingresar mercadería ya vencida.");

            if (controlan.Contains(detalle.ProductoId) && !detalle.FechaVencimiento.HasValue)
                throw new BusinessException(
                    "El producto controla vencimiento: indica la fecha de vencimiento de la entrada.");
        }
    }

    public async Task ValidarDetallesAsync(IReadOnlyCollection<MovimientoInventarioDetalleRequest> detalles,
        CancellationToken cancellationToken)
    {
        var productoIds = detalles.Select(x => x.ProductoId).Distinct().ToList();

        var productosActivos = await dbContext.Productos
            .Where(x => productoIds.Contains(x.Id) && x.Activo)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        foreach (var detalle in detalles)
        {
            if (detalle.Cantidad <= 0)
            {
                throw new BusinessException("La cantidad de cada detalle debe ser mayor que cero.");
            }

            if (!productosActivos.Contains(detalle.ProductoId))
            {
                throw new NotFoundException(nameof(ProductoEntity), detalle.ProductoId);
            }

            if (detalle.CostoUnitario.HasValue && detalle.CostoUnitario.Value < 0)
            {
                throw new BusinessException("El costo unitario no puede ser negativo.");
            }
        }
    }
}
