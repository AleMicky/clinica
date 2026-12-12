using Clinica.Api.Data;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Modules.Recepcion.Admision.Enums;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Services;

/// <summary>
/// Emergencias: triaje y atención. EnEspera → EnAtencion → Alta | Internado | Derivado.
/// </summary>
public sealed class EmergenciaService(
    AppDbContext dbContext,
    ICorrelativoService correlativoService) : IEmergenciaService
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

        // Cola: más urgente primero y, a igual prioridad, quien llegó antes. Historial: lo más reciente primero.
        var ordenada = soloActivas
            ? query.OrderBy(x => x.Prioridad).ThenBy(x => x.FechaHoraIngreso)
            : query.OrderByDescending(x => x.FechaHoraIngreso);

        var items = await ordenada
            .Skip((pagination.ValidPage - 1) * pagination.ValidPageSize)
            .Take(pagination.ValidPageSize)
            .ToListAsync(ct);

        return new PagedResult<EmergenciaResponse>(
            items.Select(Map).ToList(), pagination.ValidPage, pagination.ValidPageSize, total);
    }

    public async Task<EmergenciaResponse> ObtenerAsync(int id, CancellationToken ct = default)
    {
        var entity = await BuildQuery().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.Activo, ct)
            ?? throw new NotFoundException("Emergencia", id);
        return Map(entity);
    }

    public async Task<EmergenciaResponse> RegistrarAsync(RegistrarEmergenciaRequest request, CancellationToken ct = default)
    {
        var admision = await dbContext.Admisiones
            .FirstOrDefaultAsync(x => x.Id == request.AdmisionId && x.Activo, ct)
            ?? throw new NotFoundException("Admision", request.AdmisionId);

        if (admision.Estado == EstadoAdmision.Cancelada)
            throw new ConflictException("No se puede registrar una emergencia con una admisión cancelada.");

        var enCurso = await Entities.AnyAsync(
            x => x.Activo &&
                 x.PacienteId == admision.PacienteId &&
                 (x.Estado == EstadoEmergencia.EnEspera || x.Estado == EstadoEmergencia.EnAtencion), ct);
        if (enCurso)
            throw new ConflictException("El paciente ya tiene una emergencia en curso.");

        var fecha = DateTime.UtcNow;

        await using var tx = await dbContext.Database.BeginTransactionAsync(ct);

        var correlativo = await correlativoService.GenerarAsync(
            new GenerarCorrelativoRequest { Codigo = "EME", Gestion = fecha.Year, Prefijo = "EME", Longitud = 6 }, ct);

        var entity = new Emergencia
        {
            Numero = correlativo.NumeroFormateado,
            AdmisionId = admision.Id,
            PacienteId = admision.PacienteId,
            FechaHoraIngreso = fecha,
            MotivoConsulta = request.MotivoConsulta.Trim(),
            Prioridad = request.Prioridad,
            Estado = EstadoEmergencia.EnEspera,
            Activo = true
        };
        AplicarSignos(entity, request.Signos);

        await Entities.AddAsync(entity, ct);
        await dbContext.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await ObtenerAsync(entity.Id, ct);
    }

    public async Task<EmergenciaResponse> ActualizarTriajeAsync(
        int id, ActualizarTriajeRequest request, CancellationToken ct = default)
    {
        var entity = await ObtenerEnCursoAsync(id, ct);

        entity.Prioridad = request.Prioridad;
        AplicarSignos(entity, request.Signos);

        await dbContext.SaveChangesAsync(ct);
        return await ObtenerAsync(id, ct);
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

        entity.Estado = request.Estado;
        entity.Conducta = request.Conducta.Trim();
        entity.FechaHoraEgreso = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(ct);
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

    private static void AplicarSignos(Emergencia entity, SignosVitalesRequest? signos)
    {
        if (signos is null)
            return;

        entity.Temperatura = signos.Temperatura;
        entity.FrecuenciaCardiaca = signos.FrecuenciaCardiaca;
        entity.FrecuenciaRespiratoria = signos.FrecuenciaRespiratoria;
        entity.PresionSistolica = signos.PresionSistolica;
        entity.PresionDiastolica = signos.PresionDiastolica;
        entity.SaturacionOxigeno = signos.SaturacionOxigeno;
    }

    private IQueryable<Emergencia> BuildQuery() =>
        Entities
            .Include(x => x.Admision)
            .Include(x => x.Paciente).ThenInclude(p => p.Persona);

    private static EmergenciaResponse Map(Emergencia x) => new()
    {
        Id = x.Id,
        Numero = x.Numero,
        AdmisionId = x.AdmisionId,
        AdmisionNumero = x.Admision.Numero,
        PacienteId = x.PacienteId,
        PacienteNombre = string.Join(" ",
            new[] { x.Paciente.Persona.Nombres, x.Paciente.Persona.ApellidoPaterno, x.Paciente.Persona.ApellidoMaterno }
                .Where(s => !string.IsNullOrWhiteSpace(s))),
        NumeroHistoriaClinica = x.Paciente.NumeroHistoriaClinica,
        FechaHoraIngreso = x.FechaHoraIngreso,
        MotivoConsulta = x.MotivoConsulta,
        Prioridad = x.Prioridad,
        Estado = x.Estado,
        Temperatura = x.Temperatura,
        FrecuenciaCardiaca = x.FrecuenciaCardiaca,
        FrecuenciaRespiratoria = x.FrecuenciaRespiratoria,
        PresionSistolica = x.PresionSistolica,
        PresionDiastolica = x.PresionDiastolica,
        SaturacionOxigeno = x.SaturacionOxigeno,
        FechaHoraAtencion = x.FechaHoraAtencion,
        FechaHoraEgreso = x.FechaHoraEgreso,
        Conducta = x.Conducta,
        Activo = x.Activo,
        FechaCreacion = x.FechaCreacion,
        FechaModificacion = x.FechaModificacion,
        CreadoPor = x.CreadoPor,
        ModificadoPor = x.ModificadoPor
    };
}
