using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity;
using Clinica.Api.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;
using ExistenciaEntity = Clinica.Api.Modules.Almacenes.Existencia.Entity.Existencia;
using ExistenciaPartidaEntity = Clinica.Api.Modules.Almacenes.ExistenciaPartida.Entity.ExistenciaPartida;
using PartidaEntity = Clinica.Api.Modules.Almacenes.PartidaInventario.Entity.PartidaInventario;


namespace Clinica.Api.Modules.Almacenes.Existencia.Services;

public interface IExistenciaMovimientoService
{
    Task ConfirmarEntradaAsync(int almacenId, MovimientoInventarioDetalle detalle,
        CancellationToken cancellationToken = default);

    Task ConfirmarSalidaAsync(int almacenId, MovimientoInventarioDetalle detalle,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Carga de una vez las existencias y los saldos por partida de los productos indicados.
    /// Confirmar un movimiento con muchos detalles hace así 2 consultas en lugar de varias
    /// por cada detalle. Es opcional: sin ella cada operación consulta por su cuenta.
    /// </summary>
    Task PrecargarAsync(int almacenId, IReadOnlyCollection<int> productoIds,
        CancellationToken cancellationToken = default);
}
public sealed class ExistenciaMovimientoService(AppDbContext dbContext)
    : IExistenciaMovimientoService
{
    // Existencias cuyos saldos por partida ya están todos en el contexto: para ellas un
    // saldo que no está en memoria tampoco está en la base, así que no se vuelve a consultar.
    private readonly HashSet<int> _saldosCargados = [];

    public async Task PrecargarAsync(int almacenId, IReadOnlyCollection<int> productoIds,
        CancellationToken cancellationToken = default)
    {
        // Las entidades quedan rastreadas; las consultas siguientes las encuentran en Local.
        await dbContext.Existencias
            .Where(x => x.AlmacenId == almacenId && productoIds.Contains(x.ProductoId))
            .LoadAsync(cancellationToken);

        var ids = dbContext.Existencias.Local
            .Where(x => x.Id > 0 && x.AlmacenId == almacenId && productoIds.Contains(x.ProductoId))
            .Select(x => x.Id)
            .ToList();
        if (ids.Count == 0) return;

        await dbContext.ExistenciasPartidas
            .Include(x => x.PartidaInventario)
            .Where(x => ids.Contains(x.ExistenciaId))
            .LoadAsync(cancellationToken);

        foreach (var id in ids) _saldosCargados.Add(id);
    }

    public async Task ConfirmarEntradaAsync(int almacenId,
        MovimientoInventarioDetalle detalle, CancellationToken cancellationToken = default)
    {
        if (detalle.Cantidad <= 0)
            throw new BusinessException("La cantidad de entrada debe ser mayor a cero.");
        if (detalle.CostoUnitario is null || detalle.CostoUnitario < 0)
            throw new BusinessException("La entrada debe tener un costo unitario válido.");


        var existencia = dbContext.Existencias.Local.FirstOrDefault(
                             x => x.AlmacenId == almacenId && x.ProductoId == detalle.ProductoId)
                         ?? await dbContext.Existencias.FirstOrDefaultAsync(
                             x => x.AlmacenId == almacenId && x.ProductoId == detalle.ProductoId,
                             cancellationToken);

        if (existencia is null)
        {
            existencia = new ExistenciaEntity
            {
                AlmacenId = almacenId,
                ProductoId = detalle.ProductoId,
                Cantidad = 0m,
                CantidadReservada = 0m,
                CostoPromedio = 0m
            };
            dbContext.Existencias.Add(existencia);
        }
        else if (!existencia.Activo)
        {
            existencia.Activo = true;
            existencia.Cantidad = 0m;
            existencia.CantidadReservada = 0m;
            existencia.CostoPromedio = 0m;
        }

        decimal cantidadNueva = existencia.Cantidad + detalle.Cantidad;
        decimal valorAnterior = existencia.Cantidad * existencia.CostoPromedio;
        decimal valorEntrada = detalle.Cantidad * detalle.CostoUnitario.Value;
        existencia.CostoPromedio = (valorAnterior + valorEntrada) / cantidadNueva;
        existencia.Cantidad = cantidadNueva;

        var partida = await ObtenerOCrearPartidaAsync(detalle, cancellationToken);

        var saldo = dbContext.ExistenciasPartidas.Local.FirstOrDefault(
                        x => x.Existencia == existencia && x.PartidaInventario == partida)
                    ?? (existencia.Id > 0 && partida.Id > 0 && !_saldosCargados.Contains(existencia.Id)
                        ? await dbContext.ExistenciasPartidas.FirstOrDefaultAsync(
                            x => x.ExistenciaId == existencia.Id && x.PartidaInventarioId == partida.Id,
                            cancellationToken)
                        : null);

        if (saldo is null)
        {
            dbContext.ExistenciasPartidas.Add(new ExistenciaPartidaEntity
            {
                Existencia = existencia,
                PartidaInventario = partida,
                Cantidad = detalle.Cantidad,
                CantidadReservada = 0m
            });
        }
        else
        {
            if (!saldo.Activo)
            {
                saldo.Activo = true;
                saldo.Cantidad = 0m;
                saldo.CantidadReservada = 0m;
            }

            saldo.Cantidad += detalle.Cantidad;
        }

        RegistrarTraza(detalle, partida, detalle.Cantidad);
    }

    /// <summary>
    /// Una entrada con lote reutiliza la partida (producto + lote) si ya existe, así el mismo
    /// lote recibido en dos entradas suma al mismo saldo. Sin lote se crea una partida propia
    /// del detalle, identificada por su código.
    /// </summary>
    private async Task<PartidaEntity> ObtenerOCrearPartidaAsync(
        MovimientoInventarioDetalle detalle, CancellationToken cancellationToken)
    {
        var lote = string.IsNullOrWhiteSpace(detalle.NumeroLote) ? null : detalle.NumeroLote.Trim();

        if (lote is not null)
        {
            var existente = dbContext.PartidasInventario.Local.FirstOrDefault(
                                x => x.ProductoId == detalle.ProductoId && x.NumeroPartida == lote)
                            ?? await dbContext.PartidasInventario.FirstOrDefaultAsync(
                                x => x.ProductoId == detalle.ProductoId && x.NumeroPartida == lote,
                                cancellationToken);

            if (existente is not null)
            {
                if (existente.FechaVencimiento != detalle.FechaVencimiento)
                    throw new BusinessException(
                        $"El lote '{lote}' ya existe con otra fecha de vencimiento ({existente.FechaVencimiento?.ToString("yyyy-MM-dd") ?? "sin fecha"}).");

                existente.Activo = true;
                return existente;
            }
        }

        var partida = new PartidaEntity
        {
            ProductoId = detalle.ProductoId,
            NumeroPartida = lote ?? $"MOVDET-{detalle.Id:D10}",
            FechaVencimiento = detalle.FechaVencimiento,
            CostoUnitario = detalle.CostoUnitario!.Value
        };
        dbContext.PartidasInventario.Add(partida);
        return partida;
    }

    /// <summary>
    /// Guarda cuánto movió el detalle en cada partida para poder revertirlo con exactitud.
    /// Solo aplica a detalles rastreados por EF: otros módulos (p. ej. quirófano) pasan un
    /// detalle suelto sin movimiento persistido y no hay nada que anular después.
    /// </summary>
    private void RegistrarTraza(MovimientoInventarioDetalle detalle,
        PartidaEntity partida, decimal cantidad)
    {
        if (dbContext.Entry(detalle).State == EntityState.Detached) return;

        dbContext.MovimientosInventarioPartidas.Add(new MovimientoInventarioPartida
        {
            MovimientoInventarioDetalle = detalle,
            PartidaInventario = partida,
            Cantidad = cantidad
        });
    }

    public async Task ConfirmarSalidaAsync(int almacenId,
        MovimientoInventarioDetalle detalle, CancellationToken cancellationToken = default)
    {
        if (detalle.Cantidad <= 0)
            throw new BusinessException("La cantidad de salida debe ser mayor a cero.");

        var existencia = dbContext.Existencias.Local.FirstOrDefault(
                             x => x.AlmacenId == almacenId && x.ProductoId == detalle.ProductoId && x.Activo)
                         ?? await dbContext.Existencias.FirstOrDefaultAsync(
                             x => x.AlmacenId == almacenId && x.ProductoId == detalle.ProductoId && x.Activo,
                             cancellationToken);
        if (existencia is null || existencia.CantidadDisponible < detalle.Cantidad)
            throw new BusinessException("Stock disponible insuficiente.");

        // Se evalúa sobre los valores en memoria: dos detalles del mismo producto en un
        // movimiento ven el saldo ya descontado por el primero, aunque aún no se guardó.
        List<ExistenciaPartidaEntity> partidas;
        if (_saldosCargados.Contains(existencia.Id))
        {
            partidas = dbContext.ExistenciasPartidas.Local
                .Where(x => x.ExistenciaId == existencia.Id && x.Activo &&
                            x.Cantidad > x.CantidadReservada)
                .OrderByDescending(x => detalle.PartidaInventarioId.HasValue && x.PartidaInventarioId == detalle.PartidaInventarioId.Value)
                .ThenBy(x => x.PartidaInventario.FechaVencimiento ?? DateOnly.MaxValue)
                .ThenBy(x => x.Id)
                .ToList();
        }
        else
        {
            partidas = await dbContext.Set<ExistenciaPartidaEntity>()
                .Include(x => x.PartidaInventario)
                .Where(x => x.ExistenciaId == existencia.Id && x.Activo &&
                            x.Cantidad > x.CantidadReservada)
                .OrderByDescending(x => detalle.PartidaInventarioId.HasValue && x.PartidaInventarioId == detalle.PartidaInventarioId.Value)
                .ThenBy(x => x.PartidaInventario.FechaVencimiento ?? DateOnly.MaxValue)
                .ThenBy(x => x.Id)
                .ToListAsync(cancellationToken);
        }

        decimal pendiente = detalle.Cantidad;
        foreach (var saldo in partidas)
        {
            if (pendiente == 0m) break;
            var esLoteSeleccionado = detalle.PartidaInventarioId.HasValue &&
                                     saldo.PartidaInventarioId == detalle.PartidaInventarioId.Value;
            var vencimiento = saldo.PartidaInventario.FechaVencimiento;
            if (!esLoteSeleccionado && vencimiento.HasValue && vencimiento.Value < DateOnly.FromDateTime(DateTime.UtcNow))
                continue;
            decimal salida = Math.Min(pendiente, saldo.CantidadDisponible);
            if (salida <= 0m) continue;
            saldo.Cantidad -= salida;
            pendiente -= salida;
            RegistrarTraza(detalle, saldo.PartidaInventario, salida);
        }
        if (partidas.Count > 0 && pendiente > 0m)
            throw new BusinessException("No hay suficiente stock despachable en partidas.");

        detalle.CostoUnitario = existencia.CostoPromedio;
        existencia.Cantidad -= detalle.Cantidad;
        // PMP no cambia al salir mercancía.
    }
}
