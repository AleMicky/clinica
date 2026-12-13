using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Microsoft.EntityFrameworkCore;
using InventarioFisicoDetalleEntity = Clinica.Api.Modules.Almacenes.InventarioFisico.Entity.InventarioFisicoDetalle;
using InventarioFisicoEntity = Clinica.Api.Modules.Almacenes.InventarioFisico.Entity.InventarioFisico;

namespace Clinica.Api.Modules.Almacenes.InventarioFisico.Services;

/// <summary>
/// Aplica al cerrar un inventario físico las diferencias contadas generando movimientos de
/// ajuste reales (entrada para sobrantes, salida para faltantes) y confirmándolos por el flujo
/// normal de inventario, de modo que existencias, partidas, costo promedio y trazas queden
/// coherentes y el ajuste pueda revertirse anulando su movimiento. No abre transacciones: lo
/// controla quien lo invoca.
/// </summary>
public sealed class InventarioFisicoAjuste(
    AppDbContext dbContext,
    IMovimientoInventarioService movimientoInventarioService)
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
        var sobrantes = detallesActivos.Where(x => x.Diferencia > 0).ToList();
        var faltantes = detallesActivos.Where(x => x.Diferencia < 0).ToList();

        int? positivoId = null;
        int? negativoId = null;

        // Primero las salidas: si el faltante no se puede cubrir, falla antes de crear la entrada.
        if (faltantes.Count > 0)
        {
            var salida = await movimientoInventarioService.CrearIntegracionAsync(
                new MovimientoInventarioIntegracionRequest
                {
                    TipoMovimiento = CodigoTipoAjusteSalida,
                    AlmacenId = inventario.AlmacenId,
                    Fecha = DateTime.UtcNow,
                    TipoReferencia = ReferenciaInventarioFisico,
                    ReferenciaId = inventario.Id,
                    Observacion = $"Ajuste negativo por inventario físico {inventario.Numero}",
                    Detalles = faltantes
                        .Select(d => new MovimientoInventarioDetalleRequest
                        {
                            ProductoId = d.ProductoId,
                            Cantidad = -d.Diferencia
                        })
                        .ToList()
                },
                confirmar: true,
                cancellationToken);
            negativoId = salida.Id;
        }

        if (sobrantes.Count > 0)
        {
            var detalles = new List<MovimientoInventarioDetalleRequest>();
            foreach (var d in sobrantes)
            {
                detalles.Add(new MovimientoInventarioDetalleRequest
                {
                    ProductoId = d.ProductoId,
                    Cantidad = d.Diferencia,
                    CostoUnitario = await ObtenerCostoReferenciaAsync(
                        inventario.AlmacenId, d.ProductoId, cancellationToken)
                });
            }

            var entrada = await movimientoInventarioService.CrearIntegracionAsync(
                new MovimientoInventarioIntegracionRequest
                {
                    TipoMovimiento = CodigoTipoAjusteEntrada,
                    AlmacenId = inventario.AlmacenId,
                    Fecha = DateTime.UtcNow,
                    TipoReferencia = ReferenciaInventarioFisico,
                    ReferenciaId = inventario.Id,
                    Observacion = $"Ajuste positivo por inventario físico {inventario.Numero}",
                    Detalles = detalles
                },
                confirmar: true,
                cancellationToken);
            positivoId = entrada.Id;
        }

        return (positivoId, negativoId);
    }

    /// <summary>
    /// Costo con el que valorar un sobrante: el promedio actual del almacén, o el de la última
    /// partida del producto si no hay existencia, o cero. Así el sobrante no altera el costo promedio.
    /// </summary>
    private async Task<decimal> ObtenerCostoReferenciaAsync(
        int almacenId, int productoId, CancellationToken cancellationToken)
    {
        var promedio = await dbContext.Existencias
            .Where(x => x.AlmacenId == almacenId && x.ProductoId == productoId && x.Activo && x.Cantidad > 0)
            .Select(x => (decimal?)x.CostoPromedio)
            .FirstOrDefaultAsync(cancellationToken);
        if (promedio.HasValue) return promedio.Value;

        return await dbContext.PartidasInventario
            .Where(x => x.ProductoId == productoId)
            .OrderByDescending(x => x.Id)
            .Select(x => x.CostoUnitario)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
