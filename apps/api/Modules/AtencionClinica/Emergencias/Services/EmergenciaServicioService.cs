using Clinica.Api.Data;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Modules.Recepcion.Admision.Entity;
using Clinica.Api.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Services;

/// <summary>Servicios prestados en una emergencia; se cobran como líneas de su admisión.</summary>
public sealed class EmergenciaServicioService(
    AppDbContext dbContext,
    EmergenciaAdmision admisiones) : IEmergenciaServicioService
{
    private DbSet<EmergenciaServicio> Entities => dbContext.Set<EmergenciaServicio>();

    public async Task<IReadOnlyList<EmergenciaServicioResponse>> ListarAsync(int emergenciaId, CancellationToken ct = default)
    {
        await ObtenerEmergenciaAsync(emergenciaId, ct);

        var items = await Consulta().AsNoTracking()
            .Where(x => x.Activo && x.EmergenciaId == emergenciaId)
            .OrderBy(x => x.Fecha).ThenBy(x => x.Id)
            .ToListAsync(ct);

        return items.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<EmergenciaServicioResponse>> RegistrarLoteAsync(
        int emergenciaId, RegistrarEmergenciaServiciosLoteRequest request, CancellationToken ct = default)
    {
        if (request.Servicios.Count == 0)
            throw new BusinessException("Agregue al menos un servicio.");

        var ownsTransaction = dbContext.Database.CurrentTransaction is null;
        await using var tx = ownsTransaction ? await dbContext.Database.BeginTransactionAsync(ct) : null;

        var emergencia = await ObtenerEmergenciaAsync(emergenciaId, ct);
        await admisiones.ValidarAdmiteCargosAsync(emergencia, "servicios", ct);

        var ids = request.Servicios.Select(s => s.ServicioId).ToList();
        if (ids.Distinct().Count() != ids.Count)
            throw new ConflictException("Un servicio está repetido: aumente su cantidad en lugar de agregarlo dos veces.");

        var yaRegistrados = await Entities
            .Where(x => x.Activo && x.EmergenciaId == emergenciaId && x.Estado == EstadoEmergenciaServicio.Registrado
                        && ids.Contains(x.ServicioId))
            .Select(x => x.ServicioId).ToListAsync(ct);
        if (yaRegistrados.Count > 0)
            throw new ConflictException("Uno de los servicios ya está en la cuenta: aumente su cantidad o anúlelo primero.");

        var activos = await dbContext.Servicio.Where(x => ids.Contains(x.Id) && x.Activo).Select(x => x.Id).ToListAsync(ct);
        var faltante = ids.FirstOrDefault(id => !activos.Contains(id));
        if (faltante != 0) throw new NotFoundException("Servicio", faltante);

        var medicoIds = request.Servicios.Where(s => s.MedicoId.HasValue).Select(s => s.MedicoId!.Value).Distinct().ToList();
        var medicos = await dbContext.Medicos.Where(x => medicoIds.Contains(x.Id) && x.Activo).Select(x => x.Id).ToListAsync(ct);
        var medicoFaltante = medicoIds.FirstOrDefault(id => !medicos.Contains(id));
        if (medicoFaltante != 0) throw new NotFoundException("Medico", medicoFaltante);

        var admision = await admisiones.AsegurarAsync(emergencia, ct);

        var fecha = DateTime.UtcNow;
        var creados = new List<EmergenciaServicio>();
        foreach (var s in request.Servicios)
        {
            var total = Math.Round(s.Cantidad * s.PrecioUnitario - s.Descuento, 2);
            var linea = new AdmisionDetalle
            {
                AdmisionId = admision.Id,
                ServicioId = s.ServicioId,
                MedicoId = s.MedicoId,
                Cantidad = s.Cantidad,
                PrecioUnitario = s.PrecioUnitario,
                Descuento = s.Descuento,
                Total = total,
                Activo = true
            };
            var entity = new EmergenciaServicio
            {
                EmergenciaId = emergencia.Id,
                ServicioId = s.ServicioId,
                MedicoId = s.MedicoId,
                Cantidad = s.Cantidad,
                PrecioUnitario = s.PrecioUnitario,
                Descuento = s.Descuento,
                Total = total,
                Observacion = string.IsNullOrWhiteSpace(s.Observacion) ? null : s.Observacion.Trim(),
                Fecha = fecha,
                Estado = EstadoEmergenciaServicio.Registrado,
                AdmisionDetalle = linea,
                Activo = true
            };
            await Entities.AddAsync(entity, ct);
            creados.Add(entity);
        }

        await dbContext.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        var idsCreados = creados.Select(c => c.Id).ToList();
        var resultado = await Consulta().AsNoTracking().Where(x => idsCreados.Contains(x.Id)).OrderBy(x => x.Id).ToListAsync(ct);
        return resultado.Select(Map).ToList();
    }

    public async Task<EmergenciaServicioResponse> AnularAsync(
        int emergenciaId, int servicioId, AnularEmergenciaServicioRequest request, CancellationToken ct = default)
    {
        var emergencia = await ObtenerEmergenciaAsync(emergenciaId, ct);

        var entity = await Entities.Include(x => x.AdmisionDetalle)
            .FirstOrDefaultAsync(x => x.Id == servicioId && x.EmergenciaId == emergenciaId && x.Activo, ct)
            ?? throw new NotFoundException("EmergenciaServicio", servicioId);

        if (entity.Estado == EstadoEmergenciaServicio.Anulado)
            throw new ConflictException("El servicio ya está anulado.");

        if (emergencia.AdmisionId is int admisionId)
        {
            var admision = await dbContext.Admisiones.FirstAsync(x => x.Id == admisionId, ct);
            EmergenciaAdmision.ValidarAbierta(admision);
        }

        if (entity.AdmisionDetalle is not null) entity.AdmisionDetalle.Activo = false;

        var motivo = request.MotivoAnulacion.Trim();
        entity.Estado = EstadoEmergenciaServicio.Anulado;
        var observacion = string.IsNullOrWhiteSpace(entity.Observacion) ? $"Anulado: {motivo}" : $"{entity.Observacion} | Anulado: {motivo}";
        entity.Observacion = observacion.Length > 300 ? observacion[..300] : observacion;

        await dbContext.SaveChangesAsync(ct);

        return Map(await Consulta().AsNoTracking().FirstAsync(x => x.Id == entity.Id, ct));
    }

    private async Task<Emergencia> ObtenerEmergenciaAsync(int id, CancellationToken ct) =>
        await dbContext.Set<Emergencia>().FirstOrDefaultAsync(x => x.Id == id && x.Activo, ct)
        ?? throw new NotFoundException("Emergencia", id);

    private IQueryable<EmergenciaServicio> Consulta() =>
        Entities.Include(x => x.Servicio)
            .Include(x => x.Medico!).ThenInclude(m => m.Empleado).ThenInclude(e => e.Persona);

    private static EmergenciaServicioResponse Map(EmergenciaServicio x) => new()
    {
        Id = x.Id,
        EmergenciaId = x.EmergenciaId,
        ServicioId = x.ServicioId,
        ServicioCodigo = x.Servicio?.Codigo,
        ServicioNombre = x.Servicio?.Nombre,
        MedicoId = x.MedicoId,
        MedicoNombre = x.Medico is null ? null : string.Join(" ",
            new[] { x.Medico.Empleado.Persona.Nombres, x.Medico.Empleado.Persona.ApellidoPaterno }
                .Where(s => !string.IsNullOrWhiteSpace(s))),
        Cantidad = x.Cantidad,
        PrecioUnitario = x.PrecioUnitario,
        Descuento = x.Descuento,
        Total = x.Total,
        Observacion = x.Observacion,
        Fecha = x.Fecha,
        Estado = x.Estado,
        Activo = x.Activo,
        FechaCreacion = x.FechaCreacion,
        FechaModificacion = x.FechaModificacion,
        CreadoPor = x.CreadoPor,
        ModificadoPor = x.ModificadoPor
    };
}
