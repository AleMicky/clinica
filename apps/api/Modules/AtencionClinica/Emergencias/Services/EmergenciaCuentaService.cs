using Clinica.Api.Data;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;
using Clinica.Api.Modules.Recepcion.Admision.Enums;
using Clinica.Api.Modules.Recepcion.Admision.Services;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Services;

public sealed class EmergenciaCuentaService(
    AppDbContext dbContext,
    IAdmisionService admisionService) : IEmergenciaCuentaService
{
    public async Task<EmergenciaCuentaResponse> ObtenerAsync(int emergenciaId, CancellationToken ct = default)
    {
        var e = await dbContext.Set<Emergencia>().AsNoTracking()
            .Include(x => x.Paciente).ThenInclude(p => p.Persona)
            .Include(x => x.Admision)
            .FirstOrDefaultAsync(x => x.Id == emergenciaId && x.Activo, ct)
            ?? throw new NotFoundException("Emergencia", emergenciaId);

        var servicios = await dbContext.Set<EmergenciaServicio>().AsNoTracking()
            .Include(x => x.Servicio)
            .Include(x => x.Medico!).ThenInclude(m => m.Empleado).ThenInclude(em => em.Persona)
            .Where(x => x.Activo && x.EmergenciaId == emergenciaId && x.Estado == EstadoEmergenciaServicio.Registrado)
            .ToListAsync(ct);

        var insumos = await dbContext.Set<EmergenciaInsumo>().AsNoTracking()
            .Include(x => x.Producto).Include(x => x.Almacen)
            .Where(x => x.Activo && x.EmergenciaId == emergenciaId && x.Estado == EstadoEmergenciaInsumo.Registrado)
            .ToListAsync(ct);

        var lineas = servicios
            .Select(s => new CuentaLineaResponse
            {
                Tipo = TipoLineaCuenta.Servicio,
                Id = s.Id,
                Descripcion = s.Servicio.Nombre,
                Referencia = s.Medico is null ? null : string.Join(" ",
                    new[] { s.Medico.Empleado.Persona.Nombres, s.Medico.Empleado.Persona.ApellidoPaterno }
                        .Where(t => !string.IsNullOrWhiteSpace(t))),
                Cantidad = s.Cantidad,
                PrecioUnitario = s.PrecioUnitario,
                Descuento = s.Descuento,
                Total = s.Total,
                Fecha = s.Fecha
            })
            .Concat(insumos.Select(i => new CuentaLineaResponse
            {
                Tipo = TipoLineaCuenta.Insumo,
                Id = i.Id,
                Descripcion = i.Producto.Nombre,
                Referencia = i.Almacen.Nombre,
                Cantidad = i.Cantidad,
                PrecioUnitario = i.PrecioUnitario,
                Descuento = 0m,
                Total = Math.Round(i.Cantidad * i.PrecioUnitario, 2),
                Fecha = i.Fecha
            }))
            .OrderBy(l => l.Fecha).ThenBy(l => l.Tipo)
            .ToList();

        var venta = e.AdmisionId is int admisionId
            ? await dbContext.Ventas.AsNoTracking()
                .Where(v => v.Activo && v.AdmisionId == admisionId && v.Estado != EstadoVenta.Anulada)
                .OrderByDescending(v => v.Id)
                .Select(v => new { v.Id, v.Numero, v.Estado })
                .FirstOrDefaultAsync(ct)
            : null;

        var internacion = await dbContext.Set<Internacion>().AsNoTracking()
            .Where(i => i.Activo && i.EmergenciaId == emergenciaId)
            .Select(i => new { i.Id, i.Numero, i.Estado })
            .FirstOrDefaultAsync(ct);

        var totalAdmision = e.AdmisionId is int idAdm
            ? await dbContext.AdmisionesDetalles.AsNoTracking()
                .Where(d => d.AdmisionId == idAdm && d.Activo).SumAsync(d => (decimal?)d.Total, ct) ?? 0m
            : 0m;

        var totalServicios = lineas.Where(l => l.Tipo == TipoLineaCuenta.Servicio).Sum(l => l.Total);
        var totalInsumos = lineas.Where(l => l.Tipo == TipoLineaCuenta.Insumo).Sum(l => l.Total);

        return new EmergenciaCuentaResponse
        {
            EmergenciaId = e.Id,
            Numero = e.Numero,
            PacienteNombre = string.Join(" ",
                new[] { e.Paciente.Persona.Nombres, e.Paciente.Persona.ApellidoPaterno, e.Paciente.Persona.ApellidoMaterno }
                    .Where(t => !string.IsNullOrWhiteSpace(t))),
            NumeroHistoriaClinica = e.Paciente.NumeroHistoriaClinica,
            Estado = e.Estado,
            FechaHoraIngreso = e.FechaHoraIngreso,
            FechaHoraEgreso = e.FechaHoraEgreso,
            AdmisionId = e.AdmisionId,
            AdmisionNumero = e.Admision?.Numero,
            AdmisionEstado = e.Admision?.Estado,
            Lineas = lineas,
            TotalServicios = totalServicios,
            TotalInsumos = totalInsumos,
            Total = totalServicios + totalInsumos,
            InternacionId = internacion?.Id,
            InternacionNumero = internacion?.Numero,
            InternacionActiva = internacion?.Estado == EstadoInternacion.Activa,
            OtrosCargos = Math.Max(0m, totalAdmision - totalServicios - totalInsumos),
            VentaId = venta?.Id,
            VentaNumero = venta?.Numero,
            VentaEstado = venta?.Estado
        };
    }

    public Task<bool> FacturarAsync(Emergencia emergencia, CancellationToken ct = default) =>
        emergencia.AdmisionId is int admisionId
            ? admisionService.EnviarAVentaAsync(admisionId, $"Alta de emergencia {emergencia.Numero}", ct)
            : Task.FromResult(false);
}
