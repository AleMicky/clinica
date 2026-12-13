using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.AlertasStock.Dtos;
using Clinica.Api.Modules.Almacenes.AlertasStock.Enums;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.Almacenes.AlertasStock.Services;

public interface IAlertasStockService
{
    Task<List<AlertaStockResponse>> ObtenerAlertasAsync(
        int? almacenId,
        TipoAlertaStock? tipo,
        int diasVencimiento = 30,
        CancellationToken cancellationToken = default);
}

public sealed class AlertasStockService(AppDbContext dbContext) : IAlertasStockService
{
    public async Task<List<AlertaStockResponse>> ObtenerAlertasAsync(
        int? almacenId,
        TipoAlertaStock? tipo,
        int diasVencimiento = 30,
        CancellationToken cancellationToken = default)
    {
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var alertas = new List<AlertaStockResponse>();

        if (!tipo.HasValue || tipo is TipoAlertaStock.SinStock or TipoAlertaStock.StockBajo)
            alertas.AddRange(await ObtenerAlertasStockAsync(almacenId, tipo, cancellationToken));

        if (!tipo.HasValue || tipo is TipoAlertaStock.ProximoVencer or TipoAlertaStock.Vencido)
            alertas.AddRange(await ObtenerAlertasVencimientoAsync(
                almacenId, tipo, hoy, hoy.AddDays(diasVencimiento), cancellationToken));

        return alertas
            .OrderBy(a => a.Tipo)
            .ThenBy(a => a.DiasParaVencer ?? int.MaxValue)
            .ThenBy(a => a.Producto)
            .ToList();
    }

    // Solo se traen las existencias que cumplen la condición de alerta y solo las columnas
    // que la respuesta necesita; el filtro corre en la base de datos, no en memoria.
    private async Task<List<AlertaStockResponse>> ObtenerAlertasStockAsync(
        int? almacenId, TipoAlertaStock? tipo, CancellationToken cancellationToken)
    {
        var query = dbContext.Existencias
            .AsNoTracking()
            .Where(e => e.Activo && e.Producto.Activo);

        if (almacenId.HasValue)
            query = query.Where(e => e.AlmacenId == almacenId.Value);

        query = tipo switch
        {
            TipoAlertaStock.SinStock => query.Where(e => e.Cantidad - e.CantidadReservada <= 0),
            TipoAlertaStock.StockBajo => query.Where(e =>
                e.Cantidad - e.CantidadReservada > 0 &&
                e.Producto.StockMinimo > 0 &&
                e.Cantidad - e.CantidadReservada <= e.Producto.StockMinimo),
            _ => query.Where(e =>
                e.Cantidad - e.CantidadReservada <= 0 ||
                (e.Producto.StockMinimo > 0 &&
                 e.Cantidad - e.CantidadReservada <= e.Producto.StockMinimo))
        };

        var filas = await query
            .Select(e => new
            {
                e.AlmacenId,
                e.ProductoId,
                Producto = e.Producto.Nombre,
                ProductoCodigo = e.Producto.Codigo,
                AlmacenNombre = e.Almacen.Nombre,
                e.Cantidad,
                e.CantidadReservada,
                e.Producto.StockMinimo
            })
            .ToListAsync(cancellationToken);

        return filas
            .Select(f =>
            {
                var disponible = f.Cantidad - f.CantidadReservada;
                return new AlertaStockResponse(
                    Tipo: disponible <= 0 ? TipoAlertaStock.SinStock : TipoAlertaStock.StockBajo,
                    AlmacenId: f.AlmacenId,
                    ProductoId: f.ProductoId,
                    Producto: f.Producto,
                    Cantidad: f.Cantidad,
                    CantidadReservada: f.CantidadReservada,
                    CantidadDisponible: disponible,
                    StockMinimo: f.StockMinimo,
                    FechaVencimiento: null,
                    DiasParaVencer: null,
                    AlmacenNombre: f.AlmacenNombre,
                    ProductoCodigo: f.ProductoCodigo);
            })
            .ToList();
    }

    private async Task<List<AlertaStockResponse>> ObtenerAlertasVencimientoAsync(
        int? almacenId, TipoAlertaStock? tipo, DateOnly hoy, DateOnly fechaLimite,
        CancellationToken cancellationToken)
    {
        var query = dbContext.ExistenciasPartidas
            .AsNoTracking()
            .Where(ep => ep.Activo &&
                         ep.Cantidad > ep.CantidadReservada &&
                         ep.PartidaInventario.FechaVencimiento != null);

        if (almacenId.HasValue)
            query = query.Where(ep => ep.Existencia.AlmacenId == almacenId.Value);

        query = tipo switch
        {
            TipoAlertaStock.Vencido => query.Where(ep => ep.PartidaInventario.FechaVencimiento < hoy),
            TipoAlertaStock.ProximoVencer => query.Where(ep =>
                ep.PartidaInventario.FechaVencimiento >= hoy &&
                ep.PartidaInventario.FechaVencimiento <= fechaLimite),
            _ => query.Where(ep => ep.PartidaInventario.FechaVencimiento <= fechaLimite)
        };

        var filas = await query
            .Select(ep => new
            {
                ep.Existencia.AlmacenId,
                ep.Existencia.ProductoId,
                Producto = ep.Existencia.Producto.Nombre,
                ProductoCodigo = ep.Existencia.Producto.Codigo,
                AlmacenNombre = ep.Existencia.Almacen.Nombre,
                ep.Existencia.Producto.StockMinimo,
                ep.Cantidad,
                ep.CantidadReservada,
                Vencimiento = ep.PartidaInventario.FechaVencimiento!.Value
            })
            .ToListAsync(cancellationToken);

        return filas
            .Select(f => new AlertaStockResponse(
                Tipo: f.Vencimiento < hoy ? TipoAlertaStock.Vencido : TipoAlertaStock.ProximoVencer,
                AlmacenId: f.AlmacenId,
                ProductoId: f.ProductoId,
                Producto: f.Producto,
                Cantidad: f.Cantidad,
                CantidadReservada: f.CantidadReservada,
                CantidadDisponible: f.Cantidad - f.CantidadReservada,
                StockMinimo: f.StockMinimo,
                FechaVencimiento: f.Vencimiento,
                DiasParaVencer: f.Vencimiento.DayNumber - hoy.DayNumber,
                AlmacenNombre: f.AlmacenNombre,
                ProductoCodigo: f.ProductoCodigo))
            .ToList();
    }
}
