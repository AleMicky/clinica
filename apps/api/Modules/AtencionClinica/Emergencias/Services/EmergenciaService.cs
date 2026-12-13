using Clinica.Api.Data;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Dtos;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Services;
using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Modules.Recepcion.Admision.Enums;
using Clinica.Api.Modules.Recepcion.Pacientes.Entity;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Services;

/// <summary>
/// Emergencias: atención. EnEspera → EnAtencion → Alta | Internado | Derivado.
/// </summary>
public sealed class EmergenciaService(
    AppDbContext dbContext,
    ICorrelativoService correlativoService,
    IInternacionService internacionService) : IEmergenciaService
{
    private DbSet<Emergencia> Entities => dbContext.Set<Emergencia>();

    public async Task<PagedResult<EmergenciaResponse>> ListarAsync(
        PaginationRequest pagination, string? search, EstadoEmergencia? estado, bool soloActivas,
        CancellationToken ct = default)
    {
        var query = BuildQuery().AsNoTracking().Where(x => x.Activo);

        if (soloActivas)
            query = query.Where(x => x.Estado == EstadoEmergencia.EnEspera || x.Estado == EstadoEmergencia.EnAtencion);
        else if (estado.HasValue)
            query = query.Where(x => x.Estado == estado.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.Numero.Contains(term) ||
                x.MotivoConsulta.Contains(term) ||
                x.Paciente.NumeroHistoriaClinica.Contains(term) ||
                x.Paciente.Persona.Nombres.Contains(term) ||
                x.Paciente.Persona.ApellidoPaterno.Contains(term) ||
                x.Paciente.Persona.NumeroDocumento.Contains(term));
        }

        var total = await query.CountAsync(ct);

        // Cola: quien llegó antes primero. Historial: lo más reciente primero.
        var ordenada = soloActivas
            ? query.OrderBy(x => x.FechaHoraIngreso)
            : query.OrderByDescending(x => x.FechaHoraIngreso);

        var items = await ordenada
            .Skip((pagination.ValidPage - 1) * pagination.ValidPageSize)
            .Take(pagination.ValidPageSize)
            .ToListAsync(ct);

        var ids = items.Select(x => x.Id).ToList();
        var internaciones = await InternacionesPorEmergenciaAsync(ids, ct);
        var pendientes = await InsumosPendientesAsync(ids, ct);

        return new PagedResult<EmergenciaResponse>(
            items.Select(x => Map(x, Buscar(internaciones, x.Id), Pendiente(pendientes, x.Id))).ToList(),
            pagination.ValidPage, pagination.ValidPageSize, total);
    }

    public async Task<EmergenciaResponse> ObtenerAsync(int id, CancellationToken ct = default)
    {
        var entity = await BuildQuery().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.Activo, ct)
            ?? throw new NotFoundException("Emergencia", id);

        var internaciones = await InternacionesPorEmergenciaAsync([entity.Id], ct);
        var pendientes = await InsumosPendientesAsync([entity.Id], ct);
        return Map(entity, Buscar(internaciones, entity.Id), Pendiente(pendientes, entity.Id));
    }

    private async Task<Dictionary<int, decimal>> InsumosPendientesAsync(List<int> emergenciaIds, CancellationToken ct)
    {
        var filas = await dbContext.Set<Clinica.Api.Modules.AtencionClinica.CargosInsumo.Entity.CargoInsumo>().AsNoTracking()
            .Where(c => c.Activo &&
                        c.Estado == Clinica.Api.Modules.AtencionClinica.CargosInsumo.Entity.EstadoCargoInsumo.PendienteCobro &&
                        c.EmergenciaId != null && emergenciaIds.Contains(c.EmergenciaId.Value))
            .GroupBy(c => c.EmergenciaId!.Value)
            .Select(g => new { Id = g.Key, Total = g.Sum(c => c.Total) })
            .ToListAsync(ct);
        return filas.ToDictionary(f => f.Id, f => f.Total);
    }

    private static decimal Pendiente(Dictionary<int, decimal> d, int id) => d.TryGetValue(id, out var v) ? v : 0m;

    private static (int Id, string Numero)? Buscar(Dictionary<int, (int Id, string Numero)> d, int id) =>
        d.TryGetValue(id, out var v) ? v : null;

    private async Task<Dictionary<int, (int Id, string Numero)>> InternacionesPorEmergenciaAsync(
        List<int> emergenciaIds, CancellationToken ct)
    {
        var filas = await dbContext.Set<Internacion>().AsNoTracking()
            .Where(i => i.Activo && i.EmergenciaId != null && emergenciaIds.Contains(i.EmergenciaId.Value))
            .Select(i => new { EmergenciaId = i.EmergenciaId!.Value, i.Id, i.Numero })
            .ToListAsync(ct);

        return filas.ToDictionary(f => f.EmergenciaId, f => (f.Id, f.Numero));
    }

    public async Task<EmergenciaResponse> RegistrarAsync(RegistrarEmergenciaRequest request, CancellationToken ct = default)
    {
        int? admisionId = null;
        if (request.AdmisionId is > 0)
        {
            var admision = await dbContext.Admisiones
                .FirstOrDefaultAsync(x => x.Id == request.AdmisionId && x.Activo, ct)
                ?? throw new NotFoundException("Admision", request.AdmisionId.Value);

            if (admision.Estado == EstadoAdmision.Cancelada)
                throw new ConflictException("No se puede registrar una emergencia con una admisión cancelada.");

            if (admision.PacienteId != request.PacienteId)
                throw new ConflictException("La admisión no pertenece al paciente seleccionado.");

            admisionId = admision.Id;
        }

        await using var tx = await dbContext.Database.BeginTransactionAsync(ct);

        var pacienteId = await ResolverPacienteAsync(request, ct);

        var enCurso = await Entities.AnyAsync(
            x => x.Activo &&
                 x.PacienteId == pacienteId &&
                 (x.Estado == EstadoEmergencia.EnEspera || x.Estado == EstadoEmergencia.EnAtencion), ct);
        if (enCurso)
            throw new ConflictException("El paciente ya tiene una emergencia en curso.");

        var fecha = DateTime.UtcNow;

        var correlativo = await correlativoService.GenerarAsync(
            new GenerarCorrelativoRequest { Codigo = "EME", Gestion = fecha.Year, Prefijo = "EME", Longitud = 6 }, ct);

        var entity = new Emergencia
        {
            Numero = correlativo.NumeroFormateado,
            AdmisionId = admisionId,
            PacienteId = pacienteId,
            FechaHoraIngreso = fecha,
            MotivoConsulta = request.MotivoConsulta.Trim(),
            Estado = EstadoEmergencia.EnEspera,
            Activo = true
        };

        await Entities.AddAsync(entity, ct);
        await dbContext.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await ObtenerAsync(entity.Id, ct);
    }

    public async Task<EmergenciaResponse> IniciarAtencionAsync(int id, CancellationToken ct = default)
    {
        var entity = await ObtenerEnCursoAsync(id, ct);

        if (entity.Estado != EstadoEmergencia.EnEspera)
            throw new ConflictException("La atención ya fue iniciada.");

        entity.Estado = EstadoEmergencia.EnAtencion;
        entity.FechaHoraAtencion = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(ct);
        return await ObtenerAsync(id, ct);
    }

    public async Task<EmergenciaResponse> CerrarAsync(int id, CerrarEmergenciaRequest request, CancellationToken ct = default)
    {
        var entity = await ObtenerEnCursoAsync(id, ct);

        if (request.Estado is not (EstadoEmergencia.Alta or EstadoEmergencia.Internado or EstadoEmergencia.Derivado))
            throw new ConflictException("El estado final debe ser Alta, Internado o Derivado.");

        if (entity.Estado != EstadoEmergencia.EnAtencion)
            throw new ConflictException("Debe iniciar la atención antes de cerrar la emergencia.");

        if (request.Estado == EstadoEmergencia.Internado && request.CamaId is not > 0)
            throw new ConflictException("Seleccione la cama para internar al paciente.");

        // Al internar, la internación y el cierre de la emergencia se confirman juntos.
        await using var tx = request.Estado == EstadoEmergencia.Internado
            ? await dbContext.Database.BeginTransactionAsync(ct)
            : null;

        if (tx is not null)
        {
            var motivo = $"Emergencia {entity.Numero}: {entity.MotivoConsulta}";
            await internacionService.IngresarDesdeEmergenciaAsync(
                entity.Id,
                entity.PacienteId,
                entity.AdmisionId,
                request.CamaId!.Value,
                motivo.Length > 500 ? motivo[..500] : motivo,
                ct);
        }

        entity.Estado = request.Estado;
        entity.Conducta = request.Conducta.Trim();
        entity.FechaHoraEgreso = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(ct);
        if (tx is not null)
            await tx.CommitAsync(ct);

        return await ObtenerAsync(id, ct);
    }

    private async Task<Emergencia> ObtenerEnCursoAsync(int id, CancellationToken ct)
    {
        var entity = await Entities.FirstOrDefaultAsync(x => x.Id == id && x.Activo, ct)
            ?? throw new NotFoundException("Emergencia", id);

        if (entity.Estado is not (EstadoEmergencia.EnEspera or EstadoEmergencia.EnAtencion))
            throw new ConflictException("La emergencia ya está cerrada.");

        return entity;
    }

    private async Task<int> ResolverPacienteAsync(RegistrarEmergenciaRequest request, CancellationToken ct)
    {
        var existe = await dbContext.Set<Paciente>().AnyAsync(x => x.Id == request.PacienteId && x.Activo, ct);
        return existe ? request.PacienteId : throw new NotFoundException("Paciente", request.PacienteId);
    }

    private IQueryable<Emergencia> BuildQuery() =>
        Entities
            .Include(x => x.Admision)
            .Include(x => x.Paciente).ThenInclude(p => p.Persona);

    private static EmergenciaResponse Map(Emergencia x, (int Id, string Numero)? internacion = null, decimal insumosPendientes = 0m) => new()
    {
        Id = x.Id,
        Numero = x.Numero,
        AdmisionId = x.AdmisionId,
        AdmisionNumero = x.Admision?.Numero,
        PacienteId = x.PacienteId,
        PacienteNombre = string.Join(" ",
            new[] { x.Paciente.Persona.Nombres, x.Paciente.Persona.ApellidoPaterno, x.Paciente.Persona.ApellidoMaterno }
                .Where(s => !string.IsNullOrWhiteSpace(s))),
        NumeroHistoriaClinica = x.Paciente.NumeroHistoriaClinica,
        FechaHoraIngreso = x.FechaHoraIngreso,
        MotivoConsulta = x.MotivoConsulta,
        Estado = x.Estado,
        FechaHoraAtencion = x.FechaHoraAtencion,
        FechaHoraEgreso = x.FechaHoraEgreso,
        Conducta = x.Conducta,
        InsumosPendientesCobro = insumosPendientes,
        InternacionId = internacion?.Id,
        InternacionNumero = internacion?.Numero,
        Activo = x.Activo,
        FechaCreacion = x.FechaCreacion,
        FechaModificacion = x.FechaModificacion,
        CreadoPor = x.CreadoPor,
        ModificadoPor = x.ModificadoPor
    };
}
