using Clinica.Api.Data;
using Clinica.Api.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;
using ExistenciaEntity = Clinica.Api.Modules.Almacenes.Existencia.Entity.Existencia;
using ExistenciaPartidaEntity = Clinica.Api.Modules.Almacenes.ExistenciaPartida.Entity.ExistenciaPartida;
using MovimientoDetalleEntity = Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity.MovimientoInventarioDetalle;
using MovimientoPartidaEntity = Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity.MovimientoInventarioPartida;

namespace Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;

/// <summary>
/// Deshace en existencias y partidas el efecto de un detalle confirmado al anular un movimiento.
/// No abre transacciones ni guarda: lo controla quien lo invoca.
/// </summary>
public sealed class MovimientoInventarioReversion(AppDbContext dbContext)
{
    /// <summary>
    /// Revierte una entrada: descuenta la cantidad de cada partida que creó y recalcula el
    /// costo promedio quitando el aporte de esta entrada. Falla si el saldo ya fue consumido
    /// o reservado, en lugar de dejar la partida y el total de la existencia descuadrados.
    /// </summary>
    public async Task RevertirEntradaAsync(
        ExistenciaEntity existencia,
        MovimientoDetalleEntity detalle,
        List<MovimientoPartidaEntity> trazas,
        CancellationToken cancellationToken)
    {
        if (existencia.CantidadDisponible < detalle.Cantidad)
        {
            throw new BusinessException(
                $"No se puede anular la entrada del producto {detalle.ProductoId}: el stock disponible ({existencia.CantidadDisponible}) es menor a la cantidad a revertir ({detalle.Cantidad}).");
        }

        var destinos = trazas.Select(x => (x.PartidaInventarioId, x.Cantidad)).ToList();
        if (destinos.Count == 0)
        {
            // Movimientos confirmados antes de existir la trazabilidad: la partida se
            // identifica por el código que generó la confirmación.
            var codigo = $"MOVDET-{detalle.Id:D10}";
            var partidaId = await dbContext.PartidasInventario
                .Where(p => p.ProductoId == detalle.ProductoId && p.NumeroPartida == codigo)
                .Select(p => (int?)p.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (partidaId.HasValue) destinos.Add((partidaId.Value, detalle.Cantidad));
        }

        foreach (var (partidaId, cantidad) in destinos)
        {
            var saldo = await ObtenerSaldoPartidaAsync(existencia.Id, partidaId, cancellationToken);
            if (saldo is null || !saldo.Activo || saldo.CantidadDisponible < cantidad)
            {
                throw new BusinessException(
                    $"No se puede anular la entrada del producto {detalle.ProductoId}: la partida {partidaId} ya no tiene {cantidad} disponibles.");
            }

            saldo.Cantidad -= cantidad;
        }

        // El PMP se calculó con esta entrada; se retira su aporte al valor del inventario.
        var cantidadRestante = existencia.Cantidad - detalle.Cantidad;
        var valorRestante = existencia.Cantidad * existencia.CostoPromedio
                            - detalle.Cantidad * (detalle.CostoUnitario ?? 0m);
        existencia.CostoPromedio = cantidadRestante > 0m
            ? Math.Max(0m, valorRestante) / cantidadRestante
            : 0m;
        existencia.Cantidad = cantidadRestante;
    }

    /// <summary>
    /// Revierte una salida: devuelve a cada partida exactamente lo que se le descontó al
    /// confirmar (según la trazabilidad) y recalcula el costo promedio con el costo de salida.
    /// </summary>
    public async Task RevertirSalidaAsync(
        ExistenciaEntity existencia,
        MovimientoDetalleEntity detalle,
        List<MovimientoPartidaEntity> trazas,
        CancellationToken cancellationToken)
    {
        var devoluciones = trazas.Select(x => (x.PartidaInventarioId, x.Cantidad)).ToList();
        if (devoluciones.Count == 0)
        {
            // Movimientos confirmados antes de existir la trazabilidad: no se sabe de qué
            // partidas salió, así que se repone a la primera partida activa (comportamiento previo).
            var partidaId = await dbContext.ExistenciasPartidas
                .Where(ep => ep.ExistenciaId == existencia.Id && ep.Activo)
                .OrderBy(ep => ep.Id)
                .Select(ep => (int?)ep.PartidaInventarioId)
                .FirstOrDefaultAsync(cancellationToken);
            if (partidaId.HasValue) devoluciones.Add((partidaId.Value, detalle.Cantidad));
        }

        foreach (var (partidaId, cantidad) in devoluciones)
        {
            var saldo = await ObtenerSaldoPartidaAsync(existencia.Id, partidaId, cancellationToken);
            if (saldo is null)
            {
                saldo = new ExistenciaPartidaEntity
                {
                    ExistenciaId = existencia.Id,
                    PartidaInventarioId = partidaId
                };
                dbContext.ExistenciasPartidas.Add(saldo);
            }
            else if (!saldo.Activo)
            {
                saldo.Activo = true;
                saldo.Cantidad = 0m;
                saldo.CantidadReservada = 0m;
            }

            saldo.Cantidad += cantidad;
        }

        // La salida se valoró al PMP vigente; al reponerla se promedia con ese costo.
        var costoSalida = detalle.CostoUnitario ?? existencia.CostoPromedio;
        var cantidadNueva = existencia.Cantidad + detalle.Cantidad;
        existencia.CostoPromedio = cantidadNueva > 0m
            ? (existencia.Cantidad * existencia.CostoPromedio + detalle.Cantidad * costoSalida) / cantidadNueva
            : 0m;
        existencia.Cantidad = cantidadNueva;
    }

    private async Task<ExistenciaPartidaEntity?> ObtenerSaldoPartidaAsync(
        int existenciaId, int partidaId, CancellationToken cancellationToken)
    {
        return dbContext.ExistenciasPartidas.Local.FirstOrDefault(
                   x => x.ExistenciaId == existenciaId && x.PartidaInventarioId == partidaId)
               ?? await dbContext.ExistenciasPartidas.FirstOrDefaultAsync(
                   x => x.ExistenciaId == existenciaId && x.PartidaInventarioId == partidaId,
                   cancellationToken);
    }
}
