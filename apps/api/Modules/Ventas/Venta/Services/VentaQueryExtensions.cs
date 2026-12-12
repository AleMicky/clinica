using Clinica.Api.Modules.Ventas.Venta.Enums;
using Microsoft.EntityFrameworkCore;
using VentaEntity = Clinica.Api.Modules.Ventas.Venta.Entity.Venta;

namespace Clinica.Api.Modules.Ventas.Venta.Services;

/// <summary>Consultas reutilizables de ventas: relaciones, filtros comunes y orden.</summary>
public static class VentaQueryExtensions
{
    /// <summary>Filtra por estado (opcional), rango de fechas y número de venta.</summary>
    public static IQueryable<VentaEntity> AplicarFiltros(
        this IQueryable<VentaEntity> query,
        EstadoVenta? estado,
        DateOnly? fechaDesde,
        DateOnly? fechaHasta,
        string? search)
    {
        if (estado.HasValue)
        {
            query = query.Where(x => x.Estado == estado.Value);
        }

        if (fechaDesde.HasValue)
        {
            var desde = fechaDesde.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(x => x.Fecha >= desde);
        }

        if (fechaHasta.HasValue)
        {
            var hasta = fechaHasta.Value.ToDateTime(TimeOnly.MaxValue);
            query = query.Where(x => x.Fecha <= hasta);
        }

        var texto = search?.Trim();

        return string.IsNullOrWhiteSpace(texto)
            ? query
            : query.Where(x => x.Numero.Contains(texto));
    }

    public static IQueryable<VentaEntity> OrdenarMasRecientesPrimero(this IQueryable<VentaEntity> query) =>
        query.OrderByDescending(x => x.Fecha).ThenByDescending(x => x.Id);

    public static IQueryable<VentaEntity> WithFullDetails(this IQueryable<VentaEntity> query)
    {
        return query
            .Include(x => x.Paciente)
            .ThenInclude(p => p.Persona)
            .Include(x => x.Vendedor)
            .ThenInclude(e => e.Persona)
            .Include(x => x.Moneda)
            .Include(x => x.Detalles)
            .ThenInclude(d => d.Servicio)
            .Include(x => x.Detalles)
            .ThenInclude(d => d.Medico)
            .ThenInclude(m => m!.Empleado)
            .ThenInclude(e => e.Persona)
            .Include(x => x.Pagadores);
    }
}