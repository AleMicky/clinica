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
using Clinica.Api.Shared.Abstractions;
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
    IInternacionService internacionService,
    IEmergenciaCuentaService cuentaService,
    EmergenciaAdmision admisiones,
    ICurrentUserService currentUser) : IEmergenciaService
{
    private DbSet<Emergencia> Entities => dbContext.Set<Emergencia>();

    public async Task<PagedResult<EmergenciaResponse>> ListarAsync(
        PaginationRequest pagination, string? search, EstadoEmergencia? estado, bool soloActivas,
        CancellationToken ct = default, DateOnly? fechaDesde = null, DateOnly? fechaHasta = null,
        bool soloPropio = false)
    {
        var query = BuildQuery().AsNoTracking().Where(x => x.Activo);

        // Sesión: el administrador ve todo; el resto, solo lo que registró su usuario.
        if (!currentUser.IsAdministrador || soloPropio)
        {
            var usuario = currentUser.UserName;
            query = string.IsNullOrEmpty(usuario)
                ? query.Where(x => false)
                : query.Where(x => x.CreadoPor == usuario);
        }

        if (fechaDesde.HasValue)
        {
            var desde = fechaDesde.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(x => x.FechaHoraIngreso >= desde);
        }
        if (fechaHasta.HasValue)
        {
            var hasta = fechaHasta.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(x => x.FechaHoraIngreso < hasta);
        }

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

        var internaciones = await InternacionesPorEmergenciaAsync(items.Select(x => x.Id).ToList(), ct);

        return new PagedResult<EmergenciaResponse>(
            items.Select(x => Map(x, Buscar(internaciones, x.Id))).ToList(),
            pagination.ValidPage, pagination.ValidPageSize, total);
    }

    public async Task<EmergenciaResponse> ObtenerAsync(int id, CancellationToken ct = default)
    {
        var entity = await BuildQuery().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.Activo, ct)
            ?? throw new NotFoundException("Emergencia", id);

        var internaciones = await InternacionesPorEmergenciaAsync([entity.Id], ct);
        return Map(entity, Buscar(internaciones, entity.Id));
    }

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

        var fecha = request.FechaHoraIngreso?.ToUniversalTime() ?? DateTime.UtcNow;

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

        // La internación (si la hay), el cierre y la facturación de la cuenta se confirman juntos.
        var ownsTransaction = dbContext.Database.CurrentTransaction is null;
        await using var tx = ownsTransaction ? await dbContext.Database.BeginTransactionAsync(ct) : null;

        if (request.Estado == EstadoEmergencia.Internado)
        {
            // La internación continúa con la cuenta de la emergencia: si aún no tiene admisión, se abre ahora.
            if (entity.AdmisionId is null)
                await admisiones.AsegurarAsync(entity, ct);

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

        // Con el alta o la derivación la cuenta se cierra y pasa a caja. Al internar, los cargos siguen en la
        // admisión mientras dure la internación.
        if (request.Estado is EstadoEmergencia.Alta or EstadoEmergencia.Derivado)
            await cuentaService.FacturarAsync(entity, ct);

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

    private static EmergenciaResponse Map(Emergencia x, (int Id, string Numero)? internacion = null) => new()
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
        InternacionId = internacion?.Id,
        InternacionNumero = internacion?.Numero,
        Activo = x.Activo,
        FechaCreacion = x.FechaCreacion,
        FechaModificacion = x.FechaModificacion,
        CreadoPor = x.CreadoPor,
        ModificadoPor = x.ModificadoPor
    };
}
