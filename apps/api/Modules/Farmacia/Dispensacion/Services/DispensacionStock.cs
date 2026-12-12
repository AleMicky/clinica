using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.Almacen.Entity;
using Clinica.Api.Modules.Farmacia.Dispensacion.Dtos;
using Clinica.Api.Modules.Farmacia.Dispensacion.Entity;
using Clinica.Api.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.Farmacia.Dispensacion.Services;

/// <summary>
/// Manejo del stock de una dispensación: valida la disponibilidad, reserva existencias y lotes (FEFO si no se
/// eligió lote), y libera o restituye lo reservado. No abre transacciones: las controla quien lo invoca.
/// </summary>
public sealed class DispensacionStock(AppDbContext dbContext)
{
    /// <summary>Verifica que el almacén tenga disponible (físico menos reservado) lo pedido de cada producto.</summary>
    public async Task ValidarDisponibilidadAsync(
        Almacen almacen,
        IReadOnlyCollection<DispensacionDetalleRequest> detalles,
        CancellationToken cancellationToken)
    {
        var agrupadoPorProducto = detalles
            .GroupBy(d => d.ProductoId)
            .Select(g => new { ProductoId = g.Key, CantidadTotal = g.Sum(x => x.Cantidad) })
            .ToList();

        foreach (var grupo in agrupadoPorProducto)
        {
            if (grupo.CantidadTotal <= 0)
            {
                throw new BusinessException("La cantidad debe ser mayor a cero.");
            }

            var existencia = await dbContext.Existencias
                .FirstOrDefaultAsync(
                    x => x.AlmacenId == almacen.Id && x.ProductoId == grupo.ProductoId && x.Activo,
                    cancellationToken);

            var disponible = existencia != null ? existencia.Cantidad - existencia.CantidadReservada : 0m;
            if (existencia is null || disponible < grupo.CantidadTotal)
            {
                var prod = await dbContext.Productos.FindAsync([grupo.ProductoId], cancellationToken);
                var prodNom = prod?.Nombre ?? $"#{grupo.ProductoId}";
                throw new BusinessException(
                    $"Stock insuficiente en {almacen.Nombre} para '{prodNom}'. Disponible: {disponible}, Solicitado: {grupo.CantidadTotal}.");
            }
        }
    }

    /// <summary>Reserva el stock de una línea (lote elegido o FEFO) y devuelve el detalle a persistir.</summary>
    public async Task<DispensacionDetalle> ReservarLineaAsync(
        int almacenId,
        DispensacionDetalleRequest det,
        CancellationToken cancellationToken)
    {
        if (det.Cantidad <= 0)
        {
            throw new BusinessException("La cantidad de cada ítem debe ser mayor a cero.");
        }

        var totalLinea = Math.Round((det.Cantidad * det.PrecioUnitario) - det.Descuento, 2);
        string? loteNombre = null;
        DateTime? fechaVenc = null;

        var existencia = await dbContext.Existencias
            .FirstAsync(
                x => x.AlmacenId == almacenId && x.ProductoId == det.ProductoId && x.Activo,
                cancellationToken);

        existencia.CantidadReservada += det.Cantidad;

        if (det.PartidaInventarioId.HasValue)
        {
            var partida = await dbContext.PartidasInventario.FindAsync([det.PartidaInventarioId.Value], cancellationToken);
            if (partida != null)
            {
                loteNombre = partida.NumeroPartida;
                if (partida.FechaVencimiento.HasValue)
                {
                    fechaVenc = partida.FechaVencimiento.Value.ToDateTime(TimeOnly.MinValue);
                }
            }

            var existenciaPartida = await dbContext.ExistenciasPartidas
                .FirstOrDefaultAsync(
                    ep => ep.ExistenciaId == existencia.Id &&
                          ep.PartidaInventarioId == det.PartidaInventarioId.Value &&
                          ep.Activo,
                    cancellationToken);

            if (existenciaPartida != null)
            {
                var dispLote = existenciaPartida.Cantidad - existenciaPartida.CantidadReservada;
                if (dispLote < det.Cantidad)
                {
                    throw new BusinessException(
                        $"El lote '{loteNombre ?? det.PartidaInventarioId.Value.ToString()}' solo tiene {dispLote} unidades disponibles.");
                }

                existenciaPartida.CantidadReservada += det.Cantidad;
            }
        }
        else
        {
            var partidasDisponibles = await dbContext.ExistenciasPartidas
                .Include(ep => ep.PartidaInventario)
                .Where(ep => ep.ExistenciaId == existencia.Id && ep.Activo && ep.Cantidad > ep.CantidadReservada)
                .OrderBy(ep => ep.PartidaInventario.FechaVencimiento ?? DateOnly.MaxValue)
                .ThenBy(ep => ep.Id)
                .ToListAsync(cancellationToken);

            decimal porReservar = det.Cantidad;
            foreach (var ep in partidasDisponibles)
            {
                if (porReservar <= 0m) break;
                var dispEp = ep.Cantidad - ep.CantidadReservada;
                if (dispEp <= 0m) continue;

                var reservaEp = Math.Min(porReservar, dispEp);
                ep.CantidadReservada += reservaEp;
                porReservar -= reservaEp;

                if (loteNombre is null)
                {
                    loteNombre = ep.PartidaInventario.NumeroPartida;
                    if (ep.PartidaInventario.FechaVencimiento.HasValue)
                    {
                        fechaVenc = ep.PartidaInventario.FechaVencimiento.Value.ToDateTime(TimeOnly.MinValue);
                    }
                }
            }
        }

        return new DispensacionDetalle
        {
            ProductoId = det.ProductoId,
            PartidaInventarioId = det.PartidaInventarioId,
            Lote = loteNombre,
            FechaVencimiento = fechaVenc,
            Cantidad = det.Cantidad,
            PrecioUnitario = det.PrecioUnitario,
            Descuento = det.Descuento,
            Total = totalLinea,
            Indicaciones = det.Indicaciones?.Trim(),
            Activo = true
        };
    }

    public async Task LiberarReservaAsync(
        int almacenId,
        List<DispensacionDetalle> detalles,
        CancellationToken cancellationToken)
    {
        foreach (var det in detalles)
        {
            var existencia = await dbContext.Existencias
                .FirstOrDefaultAsync(
                    x => x.AlmacenId == almacenId && x.ProductoId == det.ProductoId && x.Activo,
                    cancellationToken);

            if (existencia is null) continue;

            existencia.CantidadReservada = Math.Max(0m, existencia.CantidadReservada - det.Cantidad);

            if (det.PartidaInventarioId.HasValue)
            {
                var ep = await dbContext.ExistenciasPartidas
                    .FirstOrDefaultAsync(
                        x => x.ExistenciaId == existencia.Id &&
                             x.PartidaInventarioId == det.PartidaInventarioId.Value &&
                             x.Activo,
                        cancellationToken);

                if (ep != null)
                {
                    ep.CantidadReservada = Math.Max(0m, ep.CantidadReservada - det.Cantidad);
                }
            }
            else
            {
                var partidasReservadas = await dbContext.ExistenciasPartidas
                    .Include(x => x.PartidaInventario)
                    .Where(x => x.ExistenciaId == existencia.Id && x.Activo && x.CantidadReservada > 0)
                    .OrderBy(x => x.PartidaInventario.FechaVencimiento ?? DateOnly.MaxValue)
                    .ThenBy(x => x.Id)
                    .ToListAsync(cancellationToken);

                decimal porLiberar = det.Cantidad;
                foreach (var ep in partidasReservadas)
                {
                    if (porLiberar <= 0m) break;
                    var liberar = Math.Min(porLiberar, ep.CantidadReservada);
                    ep.CantidadReservada = Math.Max(0m, ep.CantidadReservada - liberar);
                    porLiberar -= liberar;
                }
            }
        }
    }

    public async Task RestituirAsync(
        int almacenId,
        List<DispensacionDetalle> detalles,
        CancellationToken cancellationToken)
    {
        foreach (var det in detalles)
        {
            var existencia = await dbContext.Existencias
                .FirstOrDefaultAsync(
                    x => x.AlmacenId == almacenId && x.ProductoId == det.ProductoId && x.Activo,
                    cancellationToken);

            if (existencia is null) continue;

            existencia.Cantidad += det.Cantidad;

            var ep = det.PartidaInventarioId.HasValue
                ? await dbContext.ExistenciasPartidas.FirstOrDefaultAsync(
                    x => x.ExistenciaId == existencia.Id &&
                         x.PartidaInventarioId == det.PartidaInventarioId.Value &&
                         x.Activo,
                    cancellationToken)
                : null;

            ep ??= await dbContext.ExistenciasPartidas
                .FirstOrDefaultAsync(x => x.ExistenciaId == existencia.Id && x.Activo, cancellationToken);

            if (ep != null)
            {
                ep.Cantidad += det.Cantidad;
            }
        }
    }
}
