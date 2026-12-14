using Clinica.Api.Data;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Dtos;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;
using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Modules.Recepcion.Admision.Enums;
using Clinica.Api.Modules.Recepcion.Admision.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.AtencionClinica.Internaciones.Services;

/// <summary>
/// Camas, internaciones (ingreso, traslado, alta) y notas de enfermería. La cama pasa a Ocupada al ingresar
/// o trasladar y vuelve a Disponible al liberarse; una cama solo aloja una internación activa.
/// </summary>
public sealed class InternacionService(
    AppDbContext dbContext,
    ICorrelativoService correlativoService,
    IAdmisionService admisionService) : IInternacionService
{
    // ============================================================ CAMAS

    public async Task<IReadOnlyCollection<CamaResponse>> ListarCamasAsync(
        EstadoCama? estado, CancellationToken ct = default)
    {
        var query = dbContext.Set<Cama>().AsNoTracking().Where(x => x.Activo);
        if (estado.HasValue)
            query = query.Where(x => x.Estado == estado.Value);

        var camas = await query.OrderBy(x => x.Codigo).ToListAsync(ct);
        return camas.Select(MapCama).ToList();
    }

    public async Task<CamaResponse> CrearCamaAsync(CamaRequest request, CancellationToken ct = default)
    {
        var codigo = request.Codigo.Trim().ToUpperInvariant();
        await ValidarCodigoUnicoAsync(codigo, null, ct);

        var cama = new Cama
        {
            Codigo = codigo,
            Ubicacion = Normalizar(request.Ubicacion),
            // Una cama nueva no puede nacer ocupada: la ocupa un ingreso.
            Estado = request.Estado == EstadoCama.Ocupada ? EstadoCama.Disponible : request.Estado,
            Activo = true
        };

        dbContext.Add(cama);
        await dbContext.SaveChangesAsync(ct);
        return MapCama(cama);
    }

    public async Task<CamaResponse> ActualizarCamaAsync(int id, CamaRequest request, CancellationToken ct = default)
    {
        var cama = await dbContext.Set<Cama>().FirstOrDefaultAsync(x => x.Id == id && x.Activo, ct)
            ?? throw new NotFoundException("Cama", id);

        var codigo = request.Codigo.Trim().ToUpperInvariant();
        await ValidarCodigoUnicoAsync(codigo, id, ct);

        // El estado Ocupada lo gobiernan las internaciones, no se edita a mano.
        if (cama.Estado == EstadoCama.Ocupada && request.Estado != EstadoCama.Ocupada)
            throw new ConflictException("La cama está ocupada por una internación activa.");
        if (cama.Estado != EstadoCama.Ocupada && request.Estado == EstadoCama.Ocupada)
            throw new ConflictException("Una cama solo pasa a ocupada al ingresar un paciente.");

        cama.Codigo = codigo;
        cama.Ubicacion = Normalizar(request.Ubicacion);
        cama.Estado = request.Estado;

        await dbContext.SaveChangesAsync(ct);
        return MapCama(cama);
    }

    private async Task ValidarCodigoUnicoAsync(string codigo, int? idActual, CancellationToken ct)
    {
        var existe = await dbContext.Set<Cama>()
            .AnyAsync(x => x.Activo && x.Codigo == codigo && x.Id != idActual, ct);
        if (existe)
            throw new ConflictException($"Ya existe una cama con el código {codigo}.");
    }

    // ============================================================ INTERNACIONES

    public async Task<PagedResult<InternacionResponse>> ListarAsync(
        PaginationRequest pagination, string? search, EstadoInternacion? estado, CancellationToken ct = default)
    {
        var query = BuildQuery().AsNoTracking().Where(x => x.Activo);

        if (estado.HasValue)
            query = query.Where(x => x.Estado == estado.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.Numero.Contains(term) ||
                x.Cama.Codigo.Contains(term) ||
                x.Paciente.NumeroHistoriaClinica.Contains(term) ||
                x.Paciente.Persona.Nombres.Contains(term) ||
                x.Paciente.Persona.ApellidoPaterno.Contains(term) ||
                x.Paciente.Persona.NumeroDocumento.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(x => x.FechaIngreso)
            .ThenByDescending(x => x.Id)
            .Skip((pagination.ValidPage - 1) * pagination.ValidPageSize)
            .Take(pagination.ValidPageSize)
            .ToListAsync(ct);

        var emergenciaIds = items.Where(x => x.EmergenciaId != null).Select(x => x.EmergenciaId!.Value).Distinct().ToList();
        var numeros = emergenciaIds.Count == 0
            ? new Dictionary<int, string>()
            : await dbContext.Set<Clinica.Api.Modules.AtencionClinica.Emergencias.Entity.Emergencia>()
                .Where(e => emergenciaIds.Contains(e.Id))
                .ToDictionaryAsync(e => e.Id, e => e.Numero, ct);

        return new PagedResult<InternacionResponse>(
            items.Select(x => MapInternacion(x, incluirNotas: false) with
            {
                EmergenciaNumero = x.EmergenciaId is int eid && numeros.TryGetValue(eid, out var n) ? n : null
            }).ToList(),
            pagination.ValidPage,
            pagination.ValidPageSize,
            total);
    }

    public async Task<InternacionResponse> ObtenerAsync(int id, CancellationToken ct = default)
    {
        var entity = await BuildQuery().AsNoTracking()
            .Include(x => x.Notas)
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, ct)
            ?? throw new NotFoundException("Internacion", id);

        var respuesta = MapInternacion(entity, incluirNotas: true);
        if (entity.EmergenciaId is int eid)
        {
            var numero = await dbContext.Set<Clinica.Api.Modules.AtencionClinica.Emergencias.Entity.Emergencia>()
                .Where(e => e.Id == eid).Select(e => e.Numero).FirstOrDefaultAsync(ct);
            respuesta = respuesta with { EmergenciaNumero = numero };
        }
        return respuesta;
    }

    public Task<InternacionResponse> IngresarAsync(IngresarInternacionRequest request, CancellationToken ct = default) =>
        IngresarCoreAsync(request, ct);

    public Task<InternacionResponse> IngresarDesdeEmergenciaAsync(
        int emergenciaId, int pacienteId, int? admisionId, int camaId, string motivoIngreso,
        CancellationToken ct = default) =>
        IngresarCoreAsync(pacienteId, admisionId, camaId, motivoIngreso, null, emergenciaId, ct);

    private async Task<InternacionResponse> IngresarCoreAsync(
        IngresarInternacionRequest request, CancellationToken ct)
    {
        var admision = await dbContext.Admisiones
            .FirstOrDefaultAsync(x => x.Id == request.AdmisionId && x.Activo, ct)
            ?? throw new NotFoundException("Admision", request.AdmisionId);

        if (admision.Estado == EstadoAdmision.Cancelada)
            throw new ConflictException("No se puede internar con una admisión cancelada.");

        return await IngresarCoreAsync(
            admision.PacienteId, admision.Id, request.CamaId, request.MotivoIngreso, request.Diagnostico, null, ct);
    }

    private async Task<InternacionResponse> IngresarCoreAsync(
        int pacienteId, int? admisionId, int camaId, string motivoIngreso, string? diagnostico,
        int? emergenciaId, CancellationToken ct)
    {
        var yaInternado = await dbContext.Set<Internacion>().AnyAsync(
            x => x.Activo && x.Estado == EstadoInternacion.Activa && x.PacienteId == pacienteId, ct);
        if (yaInternado)
            throw new ConflictException("El paciente ya tiene una internación activa.");

        // Si el llamador (p. ej. el cierre de una emergencia) ya abrió una transacción, se une a ella.
        var tx = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(ct)
            : null;
        await using var _ = tx;

        var cama = await ObtenerCamaDisponibleAsync(camaId, ct);
        var fecha = DateTime.UtcNow;

        var correlativo = await correlativoService.GenerarAsync(
            new GenerarCorrelativoRequest { Codigo = "INT", Gestion = fecha.Year, Prefijo = "INT", Longitud = 6 }, ct);

        var entity = new Internacion
        {
            Numero = correlativo.NumeroFormateado,
            AdmisionId = admisionId,
            PacienteId = pacienteId,
            EmergenciaId = emergenciaId,
            CamaId = cama.Id,
            FechaIngreso = fecha,
            MotivoIngreso = motivoIngreso.Trim(),
            Diagnostico = Normalizar(diagnostico),
            Estado = EstadoInternacion.Activa,
            Activo = true
        };
        cama.Estado = EstadoCama.Ocupada;

        dbContext.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        if (tx is not null)
            await tx.CommitAsync(ct);

        return await ObtenerAsync(entity.Id, ct);
    }

    public async Task<InternacionResponse> TrasladarAsync(
        int id, TrasladarInternacionRequest request, CancellationToken ct = default)
    {
        var entity = await ObtenerActivaAsync(id, ct);

        if (entity.CamaId == request.CamaId)
            throw new ConflictException("El paciente ya está en esa cama.");

        await using var tx = await dbContext.Database.BeginTransactionAsync(ct);

        var destino = await ObtenerCamaDisponibleAsync(request.CamaId, ct);
        var origen = await dbContext.Set<Cama>().FirstAsync(x => x.Id == entity.CamaId, ct);

        origen.Estado = EstadoCama.Disponible;
        destino.Estado = EstadoCama.Ocupada;
        entity.CamaId = destino.Id;

        await dbContext.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await ObtenerAsync(id, ct);
    }

    public async Task<InternacionResponse> DarAltaAsync(int id, AltaInternacionRequest request, CancellationToken ct = default)
    {
        var entity = await ObtenerActivaAsync(id, ct);

        await using var tx = await dbContext.Database.BeginTransactionAsync(ct);

        var cama = await dbContext.Set<Cama>().FirstAsync(x => x.Id == entity.CamaId, ct);
        cama.Estado = EstadoCama.Disponible;

        entity.Estado = EstadoInternacion.Alta;
        entity.FechaAlta = DateTime.UtcNow;
        entity.MotivoAlta = request.MotivoAlta.Trim();

        await dbContext.SaveChangesAsync(ct);

        // Si la internación continúa la cuenta de una emergencia, al darle el alta esa cuenta pasa a caja.
        if (entity is { EmergenciaId: not null, AdmisionId: int admisionId })
            await admisionService.EnviarAVentaAsync(admisionId, $"Alta de internación {entity.Numero}", ct);

        await tx.CommitAsync(ct);

        return await ObtenerAsync(id, ct);
    }

    public async Task<InternacionResponse> AgregarNotaAsync(int id, NotaEnfermeriaRequest request, CancellationToken ct = default)
    {
        var entity = await ObtenerActivaAsync(id, ct);

        dbContext.Add(new NotaEnfermeria
        {
            InternacionId = entity.Id,
            FechaHora = DateTime.UtcNow,
            Nota = request.Nota.Trim(),
            Temperatura = request.Temperatura,
            FrecuenciaCardiaca = request.FrecuenciaCardiaca,
            FrecuenciaRespiratoria = request.FrecuenciaRespiratoria,
            PresionSistolica = request.PresionSistolica,
            PresionDiastolica = request.PresionDiastolica,
            SaturacionOxigeno = request.SaturacionOxigeno,
            Activo = true
        });
        await dbContext.SaveChangesAsync(ct);

        return await ObtenerAsync(id, ct);
    }

    // ============================================================ HELPERS

    private async Task<Internacion> ObtenerActivaAsync(int id, CancellationToken ct)
    {
        var entity = await dbContext.Set<Internacion>().FirstOrDefaultAsync(x => x.Id == id && x.Activo, ct)
            ?? throw new NotFoundException("Internacion", id);

        if (entity.Estado != EstadoInternacion.Activa)
            throw new ConflictException("La internación ya tiene el alta registrada.");

        return entity;
    }

    private async Task<Cama> ObtenerCamaDisponibleAsync(int camaId, CancellationToken ct)
    {
        var cama = await dbContext.Set<Cama>().FirstOrDefaultAsync(x => x.Id == camaId && x.Activo, ct)
            ?? throw new NotFoundException("Cama", camaId);

        if (cama.Estado != EstadoCama.Disponible)
            throw new ConflictException($"La cama {cama.Codigo} no está disponible.");

        return cama;
    }

    private IQueryable<Internacion> BuildQuery() =>
        dbContext.Set<Internacion>()
            .Include(x => x.Admision)
            .Include(x => x.Cama)
            .Include(x => x.Paciente).ThenInclude(p => p.Persona);

    private static CamaResponse MapCama(Cama x) => new()
    {
        Id = x.Id,
        Codigo = x.Codigo,
        Ubicacion = x.Ubicacion,
        Estado = x.Estado,
        Activo = x.Activo,
        FechaCreacion = x.FechaCreacion,
        FechaModificacion = x.FechaModificacion,
        CreadoPor = x.CreadoPor,
        ModificadoPor = x.ModificadoPor
    };

    private static InternacionResponse MapInternacion(Internacion x, bool incluirNotas) => new()
    {
        Id = x.Id,
        Numero = x.Numero,
        EmergenciaId = x.EmergenciaId,
        AdmisionId = x.AdmisionId,
        AdmisionNumero = x.Admision?.Numero,
        PacienteId = x.PacienteId,
        PacienteNombre = NombrePaciente(x.Paciente),
        NumeroHistoriaClinica = x.Paciente.NumeroHistoriaClinica,
        CamaId = x.CamaId,
        CamaCodigo = x.Cama.Codigo,
        CamaUbicacion = x.Cama.Ubicacion,
        FechaIngreso = x.FechaIngreso,
        MotivoIngreso = x.MotivoIngreso,
        Diagnostico = x.Diagnostico,
        Estado = x.Estado,
        FechaAlta = x.FechaAlta,
        MotivoAlta = x.MotivoAlta,
        Notas = incluirNotas
            ? x.Notas.Where(n => n.Activo).OrderByDescending(n => n.FechaHora).Select(n => new NotaEnfermeriaResponse
            {
                Id = n.Id,
                FechaHora = n.FechaHora,
                Nota = n.Nota,
                Temperatura = n.Temperatura,
                FrecuenciaCardiaca = n.FrecuenciaCardiaca,
                FrecuenciaRespiratoria = n.FrecuenciaRespiratoria,
                PresionSistolica = n.PresionSistolica,
                PresionDiastolica = n.PresionDiastolica,
                SaturacionOxigeno = n.SaturacionOxigeno,
                CreadoPor = n.CreadoPor
            }).ToList()
            : [],
        Activo = x.Activo,
        FechaCreacion = x.FechaCreacion,
        FechaModificacion = x.FechaModificacion,
        CreadoPor = x.CreadoPor,
        ModificadoPor = x.ModificadoPor
    };

    private static string NombrePaciente(Clinica.Api.Modules.Recepcion.Pacientes.Entity.Paciente p) =>
        string.Join(" ", new[] { p.Persona.Nombres, p.Persona.ApellidoPaterno, p.Persona.ApellidoMaterno }
            .Where(s => !string.IsNullOrWhiteSpace(s)));

    private static string? Normalizar(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
