using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Enums;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Enums;
using Clinica.Api.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;
using ExistenciaEntity = Clinica.Api.Modules.Almacenes.Existencia.Entity.Existencia;
using InventarioFisicoDetalleEntity = Clinica.Api.Modules.Almacenes.InventarioFisico.Entity.InventarioFisicoDetalle;
using InventarioFisicoEntity = Clinica.Api.Modules.Almacenes.InventarioFisico.Entity.InventarioFisico;
using MovimientoDetalleEntity = Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity.MovimientoInventarioDetalle;
using MovimientoEntity = Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity.MovimientoInventario;
using TipoMovimientoInventarioEntity =
    Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Entity.TipoMovimientoInventario;

namespace Clinica.Api.Modules.Almacenes.InventarioFisico.Services;

/// <summary>
/// Aplica al cerrar un inventario físico las diferencias contadas: ajusta las existencias y
/// registra los movimientos de ajuste. No abre transacciones: lo controla quien lo invoca.
/// </summary>
public sealed class InventarioFisicoAjuste(AppDbContext dbContext)
{
    private const string CodigoTipoAjusteEntrada = "AJUSTE_INV_ENTRADA";
    private const string CodigoTipoAjusteSalida = "AJUSTE_INV_SALIDA";
    private const string ReferenciaInventarioFisico = "InventarioFisico";

    /// <summary>Devuelve los identificadores de los movimientos de ajuste positivo y negativo creados.</summary>
    public async Task<(int? PositivoId, int? NegativoId)> AplicarCierreAsync(
        InventarioFisicoEntity inventario,
        IReadOnlyCollection<InventarioFisicoDetalleEntity> detallesActivos,
        CancellationToken cancellationToken)
    {
        var detallesPositivos = detallesActivos
            .Where(x => x.Diferencia > 0)
            .ToList();

        var detallesNegativos = detallesActivos
            .Where(x => x.Diferencia < 0)
            .ToList();

        var ajustePositivoTipoId = detallesPositivos.Count > 0
            ? (await ObtenerTipoAjustePorCodigoAsync(
                CodigoTipoAjusteEntrada,
                NaturalezaMovimiento.Entrada,
                cancellationToken)).Id
            : (int?)null;

        var ajusteNegativoTipoId = detallesNegativos.Count > 0
            ? (await ObtenerTipoAjustePorCodigoAsync(
                CodigoTipoAjusteSalida,
                NaturalezaMovimiento.Salida,
                cancellationToken)).Id
            : (int?)null;

        foreach (var detalle in detallesActivos)
        {
            await AplicarDiferenciaExistenciaAsync(
                inventario.AlmacenId,
                detalle.ProductoId,
                detalle.Diferencia,
                cancellationToken);
        }

        return await CrearMovimientosAjusteAsync(
            inventario,
            detallesPositivos,
            detallesNegativos,
            ajustePositivoTipoId,
            ajusteNegativoTipoId,
            cancellationToken);
    }

    private async Task<TipoMovimientoInventarioEntity> ObtenerTipoAjustePorCodigoAsync(
        string codigo,
        NaturalezaMovimiento naturaleza,
        CancellationToken cancellationToken)
    {
        var tipo = await dbContext.TiposMovimientoInventario
            .FirstOrDefaultAsync(
                x => x.Codigo == codigo && x.Naturaleza == naturaleza && x.Activo,
                cancellationToken);

        if (tipo is null)
        {
            throw new BusinessException(
                $"No existe un tipo de movimiento de inventario con código '{codigo}' y naturaleza {naturaleza}. " +
                "Configúralo antes de cerrar un inventario físico.");
        }

        return tipo;
    }

    private async Task AplicarDiferenciaExistenciaAsync(
        int almacenId,
        int productoId,
        decimal diferencia,
        CancellationToken cancellationToken)
    {
        if (diferencia == 0)
        {
            return;
        }

        var existencia = await dbContext.Existencias
            .FirstOrDefaultAsync(
                x => x.AlmacenId == almacenId &&
                     x.ProductoId == productoId,
                cancellationToken);

        if (existencia is null)
        {
            if (diferencia < 0)
            {
                throw new BusinessException(
                    $"No se puede ajustar el stock del producto {productoId} porque la diferencia es negativa y no existe una existencia registrada en el almacén.");
            }

            dbContext.Existencias.Add(new ExistenciaEntity
            {
                AlmacenId = almacenId,
                ProductoId = productoId,
                Cantidad = diferencia,
                CantidadReservada = 0
            });

            return;
        }

        var nuevaCantidad = existencia.Cantidad + diferencia;

        if (nuevaCantidad < 0)
        {
            throw new BusinessException(
                $"El ajuste del producto {productoId} deja el stock del almacén en un valor negativo.");
        }

        existencia.Cantidad = nuevaCantidad;
    }

    private async Task<(int? PositivoId, int? NegativoId)> CrearMovimientosAjusteAsync(
        InventarioFisicoEntity inventario,
        IReadOnlyCollection<InventarioFisicoDetalleEntity> detallesPositivos,
        IReadOnlyCollection<InventarioFisicoDetalleEntity> detallesNegativos,
        int? tipoAjusteEntradaId,
        int? tipoAjusteSalidaId,
        CancellationToken cancellationToken)
    {
        int? positivoId = null;
        int? negativoId = null;

        if (detallesPositivos.Count > 0)
        {
            var movimiento = new MovimientoEntity
            {
                Numero = $"INV{inventario.Id}-PA",
                TipoMovimientoInventarioId = tipoAjusteEntradaId!.Value,
                AlmacenId = inventario.AlmacenId,
                FechaMovimiento = DateTime.UtcNow,
                Estado = EstadoMovimientoInventario.Confirmado,
                FechaConfirmacion = DateTime.UtcNow,
                ReferenciaTipo = ReferenciaInventarioFisico,
                ReferenciaId = inventario.Id,
                EsIntegrado = true,
                Observacion = $"Ajuste positivo por inventario físico {inventario.Numero}"
            };

            foreach (var detalle in detallesPositivos)
            {
                movimiento.Detalles.Add(new MovimientoDetalleEntity
                {
                    ProductoId = detalle.ProductoId,
                    Cantidad = detalle.Diferencia
                });
            }

            dbContext.MovimientosInventario.Add(movimiento);
            await dbContext.SaveChangesAsync(cancellationToken);

            positivoId = movimiento.Id;
        }

        if (detallesNegativos.Count > 0)
        {
            var movimiento = new MovimientoEntity
            {
                Numero = $"INV{inventario.Id}-NA",
                TipoMovimientoInventarioId = tipoAjusteSalidaId!.Value,
                AlmacenId = inventario.AlmacenId,
                FechaMovimiento = DateTime.UtcNow,
                Estado = EstadoMovimientoInventario.Confirmado,
                FechaConfirmacion = DateTime.UtcNow,
                ReferenciaTipo = ReferenciaInventarioFisico,
                ReferenciaId = inventario.Id,
                EsIntegrado = true,
                Observacion = $"Ajuste negativo por inventario físico {inventario.Numero}"
            };

            foreach (var detalle in detallesNegativos)
            {
                movimiento.Detalles.Add(new MovimientoDetalleEntity
                {
                    ProductoId = detalle.ProductoId,
                    Cantidad = -detalle.Diferencia
                });
            }

            dbContext.MovimientosInventario.Add(movimiento);
            await dbContext.SaveChangesAsync(cancellationToken);

            negativoId = movimiento.Id;
        }

        return (positivoId, negativoId);
    }
}
