using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.Cobro.Dtos;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Excel;
using Microsoft.EntityFrameworkCore;
using CobroEntity = Clinica.Api.Modules.Cajas.Cobro.Entity.Cobro;

namespace Clinica.Api.Modules.Cajas.Cobro.Services;

/// <summary>Métricas analíticas y exportación a Excel de los cobros.</summary>
public sealed class CobroReporteService(
    AppDbContext dbContext,
    CobroConsulta consulta,
    ICurrentUserService currentUserService,
    IExcelReportGenerator excelReportGenerator) : ICobroReporteService
{
    public async Task<CobroMetricsResponse> ObtenerMetricasAsync(
        string? search = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Set<CobroEntity>()
            .AsNoTracking()
            .Where(x => x.Activo);

        var filtrada = await consulta.FiltrarAsync(
            query, null, fechaDesde, fechaHasta, search, cancellationToken);

        if (filtrada is null)
        {
            return new CobroMetricsResponse();
        }

        query = filtrada;

        var stats = await query
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                PendientesCobro = g.Count(x => x.Estado == EstadoCobro.Registrado),
                Completados = g.Count(x => x.Estado == EstadoCobro.Confirmado),
                Anulados = g.Count(x => x.Estado == EstadoCobro.Anulado),
                TotalMontoCobrado = g.Sum(x => x.Estado == EstadoCobro.Confirmado ? x.Total : 0m),
                TotalMontoPendiente = g.Sum(x => x.Estado == EstadoCobro.Registrado ? x.Total : 0m)
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (stats is null)
        {
            return new CobroMetricsResponse();
        }

        var confirmedQuery = query.Where(x => x.Estado == EstadoCobro.Confirmado);

        var rawTendencia = await confirmedQuery
            .GroupBy(x => x.FechaHora.Date)
            .Select(g => new
            {
                Fecha = g.Key,
                Monto = g.Sum(x => x.Total),
                Cantidad = g.Count()
            })
            .OrderBy(x => x.Fecha)
            .ToListAsync(cancellationToken);

        var tendenciaDiaria = rawTendencia
            .Select(x => new CobroDiarioDto
            {
                Fecha = x.Fecha.ToString("yyyy-MM-dd"),
                Monto = x.Monto,
                Cantidad = x.Cantidad
            })
            .ToList();

        var rawMetodos = await confirmedQuery
            .SelectMany(x => x.Detalles)
            .GroupBy(d => d.MetodoPago != null ? d.MetodoPago.Nombre : "Otro")
            .Select(g => new
            {
                MetodoPago = g.Key,
                Monto = g.Sum(d => d.MontoMonedaBase > 0 ? d.MontoMonedaBase : d.Monto),
                Cantidad = g.Count()
            })
            .OrderByDescending(x => x.Monto)
            .ToListAsync(cancellationToken);

        var totalMetodosMonto = rawMetodos.Sum(m => m.Monto);

        var metodosPago = rawMetodos
            .Select(x => new CobroMetodoPagoDto
            {
                MetodoPago = x.MetodoPago,
                Monto = x.Monto,
                Cantidad = x.Cantidad,
                Porcentaje = totalMetodosMonto > 0 ? Math.Round((x.Monto / totalMetodosMonto) * 100m, 1) : 0m
            })
            .ToList();

        var porCaja = await confirmedQuery
            .Where(x => x.TurnoCaja != null && x.TurnoCaja.Caja != null)
            .GroupBy(x => x.TurnoCaja!.Caja!.Nombre)
            .Select(g => new CobroPorCajaDto
            {
                CajaNombre = g.Key,
                Monto = g.Sum(x => x.Total),
                Cantidad = g.Count()
            })
            .OrderByDescending(x => x.Monto)
            .Take(5)
            .ToListAsync(cancellationToken);

        var ticketPromedio = stats.Completados > 0
            ? Math.Round(stats.TotalMontoCobrado / stats.Completados, 2)
            : 0m;

        return new CobroMetricsResponse
        {
            TotalCobros = stats.Total,
            PendientesCobro = stats.PendientesCobro,
            Completados = stats.Completados,
            Anulados = stats.Anulados,
            TotalMontoCobrado = stats.TotalMontoCobrado,
            TotalMontoPendiente = stats.TotalMontoPendiente,
            TicketPromedio = ticketPromedio,
            TendenciaDiaria = tendenciaDiaria,
            MetodosPago = metodosPago,
            PorCaja = porCaja
        };
    }

    public async Task<byte[]> ExportarExcelAsync(
        string? search,
        EstadoCobro? estado = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        CancellationToken cancellationToken = default)
    {
        var query = consulta.ConRelaciones().AsNoTracking();

        var filtrada = await consulta.FiltrarAsync(
            query, estado, fechaDesde, fechaHasta, search, cancellationToken);

        if (filtrada is null)
        {
            return [];
        }

        query = filtrada;

        var cobros = await CobroConsulta.Ordenar(query)
            .ToListAsync(cancellationToken);

        var options = new ExcelReportOptions
        {
            Title = "Reporte General de Cobranzas y Recaudación",
            Subtitle = "Módulo de Cajas & Tesorería",
            SheetName = "Cobranzas",
            HeaderColor = "#0284C7",
            GeneratedBy = currentUserService.UserId?.ToString()
        };

        return excelReportGenerator.Generate(options, cobros, builder =>
        {
            builder.AddColumn("N° Cobro", x => x.Numero, ExcelColumnAlignment.Center);
            builder.AddDateTimeColumn("Fecha y Hora", x => x.FechaHora);
            builder.AddColumn("N° Venta", x => x.VentaPagador != null && x.VentaPagador.Venta != null ? x.VentaPagador.Venta.Numero : "-", ExcelColumnAlignment.Center);
            builder.AddColumn("Paciente / Pagador", x =>
            {
                if (x.VentaPagador?.Venta?.Paciente?.Persona != null)
                {
                    var p = x.VentaPagador.Venta.Paciente.Persona;
                    return $"{p.Nombres} {p.ApellidoPaterno} {p.ApellidoMaterno}".Trim();
                }
                if (x.VentaPagador?.Convenio != null)
                {
                    return x.VentaPagador.Convenio.Nombre;
                }
                return "Particular";
            });
            builder.AddColumn("N° Documento", x => x.VentaPagador?.Venta?.Paciente?.Persona?.NumeroDocumento ?? "-", ExcelColumnAlignment.Center);
            builder.AddColumn("N° Historia", x => x.VentaPagador?.Venta?.Paciente?.NumeroHistoriaClinica ?? "-", ExcelColumnAlignment.Center);
            builder.AddColumn("Caja", x => x.TurnoCaja?.Caja?.Nombre ?? "-", ExcelColumnAlignment.Center);
            builder.AddColumn("Cajero", x => x.TurnoCaja?.Empleado?.Persona != null ? $"{x.TurnoCaja.Empleado.Persona.Nombres} {x.TurnoCaja.Empleado.Persona.ApellidoPaterno}".Trim() : "-");
            builder.AddColumn("Métodos de Pago", x => x.Detalles != null && x.Detalles.Count > 0
                ? string.Join(", ", x.Detalles.Select(d => d.MetodoPago != null ? $"{d.MetodoPago.Nombre}: Bs. {d.Monto:N2}" : $"Bs. {d.Monto:N2}"))
                : "-");
            builder.AddCurrencyColumn("Monto Total", x => x.Total);
            builder.AddColumn("Estado", x => x.Estado switch
            {
                EstadoCobro.Registrado => "Por Cobrar",
                EstadoCobro.Confirmado => "Cobrado",
                EstadoCobro.Anulado => "Anulado",
                EstadoCobro.DevueltoParcial => "Devuelto Parcial",
                EstadoCobro.Devuelto => "Devuelto",
                _ => x.Estado.ToString()
            }, ExcelColumnAlignment.Center);
            builder.AddColumn("Observación", x => x.Observacion ?? "-");
        });
    }
}
