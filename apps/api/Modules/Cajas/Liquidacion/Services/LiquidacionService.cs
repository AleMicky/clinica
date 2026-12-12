using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.Liquidacion.Dtos;
using Clinica.Api.Modules.Cajas.Liquidacion.Entity;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using LiquidacionEntity = Clinica.Api.Modules.Cajas.Liquidacion.Entity.Liquidacion;
using ArqueoCajaEntity = Clinica.Api.Modules.Cajas.ArqueoCaja.Entity.ArqueoCaja;
using TurnoCajaEntity = Clinica.Api.Modules.Cajas.TurnoCaja.Entity.TurnoCaja;

namespace Clinica.Api.Modules.Cajas.Liquidacion.Services;

/// <summary>
/// Liquidación de turnos de caja a tesorería: Pendiente → Liquidada | Anulada.
/// Solo se liquida un turno cerrado que tiene arqueo; un turno tiene a lo sumo una liquidación vigente.
/// </summary>
public sealed class LiquidacionService(
    AppDbContext dbContext,
    ICorrelativoService correlativoService,
    ICurrentUserService currentUserService) : ILiquidacionService
{
    private DbSet<LiquidacionEntity> Entities => dbContext.Set<LiquidacionEntity>();

    public async Task<PagedResult<LiquidacionResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        EstadoLiquidacion? estado,
        CancellationToken cancellationToken = default)
    {
        var query = BuildQuery().AsNoTracking().Where(x => x.Activo);

        if (estado.HasValue)
            query = query.Where(x => x.Estado == estado.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.Numero.Contains(term) ||
                x.TurnoCaja.Caja.Codigo.Contains(term) ||
                x.TurnoCaja.Caja.Nombre.Contains(term) ||
                (x.Observacion != null && x.Observacion.Contains(term)));
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(x => x.FechaHora)
            .ThenByDescending(x => x.Id)
            .Skip((pagination.ValidPage - 1) * pagination.ValidPageSize)
            .Take(pagination.ValidPageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<LiquidacionResponse>(
            items.Select(MapToResponse).ToList(),
            pagination.ValidPage,
            pagination.ValidPageSize,
            total);
    }

    public async Task<LiquidacionResponse> ObtenerAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await BuildQuery().AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken)
            ?? throw new NotFoundException("Liquidacion", id);

        return MapToResponse(entity);
    }

    public async Task<IReadOnlyCollection<TurnoPorLiquidarResponse>> ListarTurnosPorLiquidarAsync(
        CancellationToken cancellationToken = default)
    {
        var turnosConLiquidacion = Entities
            .Where(l => l.Activo && l.Estado != EstadoLiquidacion.Anulada)
            .Select(l => l.TurnoCajaId);

        var arqueos = await dbContext.Set<ArqueoCajaEntity>()
            .AsNoTracking()
            .Where(a => a.Activo &&
                        a.TurnoCaja.Activo &&
                        a.TurnoCaja.Estado == EstadoTurnoCaja.Cerrado &&
                        !turnosConLiquidacion.Contains(a.TurnoCajaId))
            .Include(a => a.TurnoCaja).ThenInclude(t => t.Caja)
            .Include(a => a.TurnoCaja).ThenInclude(t => t.Empleado).ThenInclude(e => e.Persona)
            .OrderByDescending(a => a.TurnoCaja.FechaHoraCierre)
            .ToListAsync(cancellationToken);

        return arqueos
            .Select(a => new TurnoPorLiquidarResponse
            {
                TurnoCajaId = a.TurnoCajaId,
                ArqueoCajaId = a.Id,
                CajaCodigo = a.TurnoCaja.Caja.Codigo,
                CajaNombre = a.TurnoCaja.Caja.Nombre,
                CajeroNombre = NombreCajero(a.TurnoCaja),
                FechaHoraApertura = a.TurnoCaja.FechaHoraApertura,
                FechaHoraCierre = a.TurnoCaja.FechaHoraCierre,
                MontoArqueado = a.TotalContado
            })
            .ToList();
    }

    public async Task<LiquidacionResponse> CrearAsync(
        CrearLiquidacionRequest request,
        CancellationToken cancellationToken = default)
    {
        var turno = await dbContext.Set<TurnoCajaEntity>()
            .FirstOrDefaultAsync(x => x.Id == request.TurnoCajaId && x.Activo, cancellationToken)
            ?? throw new NotFoundException("TurnoCaja", request.TurnoCajaId);

        if (turno.Estado != EstadoTurnoCaja.Cerrado)
            throw new ConflictException("Solo se puede liquidar un turno de caja cerrado.");

        var arqueo = await dbContext.Set<ArqueoCajaEntity>()
            .AsNoTracking()
            .Where(x => x.TurnoCajaId == turno.Id && x.Activo)
            .OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ConflictException("El turno de caja no tiene arqueo registrado.");

        var yaLiquidado = await Entities.AnyAsync(
            x => x.TurnoCajaId == turno.Id && x.Activo && x.Estado != EstadoLiquidacion.Anulada,
            cancellationToken);

        if (yaLiquidado)
            throw new ConflictException("El turno de caja ya tiene una liquidación vigente.");

        var fecha = DateTime.UtcNow;

        await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var correlativo = await correlativoService.GenerarAsync(
            new GenerarCorrelativoRequest
            {
                Codigo = "LIQ",
                Gestion = fecha.Year,
                Prefijo = "LIQ",
                Longitud = 6
            },
            cancellationToken);

        var entity = new LiquidacionEntity
        {
            Numero = correlativo.NumeroFormateado,
            TurnoCajaId = turno.Id,
            ArqueoCajaId = arqueo.Id,
            FechaHora = fecha,
            MontoArqueado = arqueo.TotalContado,
            Estado = EstadoLiquidacion.Pendiente,
            Observacion = Normalizar(request.Observacion),
            Activo = true
        };

        await Entities.AddAsync(entity, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        return await ObtenerAsync(entity.Id, cancellationToken);
    }

    public async Task<LiquidacionResponse> LiquidarAsync(
        int id,
        ConfirmarLiquidacionRequest request,
        CancellationToken cancellationToken = default)
    {
        var entity = await ObtenerParaCambioAsync(id, cancellationToken);

        if (entity.Estado != EstadoLiquidacion.Pendiente)
            throw new ConflictException("Solo se puede liquidar una liquidación pendiente.");

        var recibido = Redondear(request.MontoRecibido);

        entity.MontoRecibido = recibido;
        entity.Diferencia = Redondear(recibido - entity.MontoArqueado);
        entity.Estado = EstadoLiquidacion.Liquidada;
        entity.FechaLiquidacion = DateTime.UtcNow;
        entity.LiquidadoPor = currentUserService.UserName;

        var observacion = Normalizar(request.Observacion);
        if (observacion is not null)
            entity.Observacion = observacion;

        await dbContext.SaveChangesAsync(cancellationToken);

        return await ObtenerAsync(id, cancellationToken);
    }

    public async Task<LiquidacionResponse> AnularAsync(
        int id,
        AnularLiquidacionRequest request,
        CancellationToken cancellationToken = default)
    {
        var entity = await ObtenerParaCambioAsync(id, cancellationToken);

        if (entity.Estado == EstadoLiquidacion.Anulada)
            throw new ConflictException("La liquidación ya está anulada.");

        entity.Estado = EstadoLiquidacion.Anulada;
        entity.MotivoAnulacion = Normalizar(request.Motivo);

        await dbContext.SaveChangesAsync(cancellationToken);

        return await ObtenerAsync(id, cancellationToken);
    }

    private async Task<LiquidacionEntity> ObtenerParaCambioAsync(int id, CancellationToken cancellationToken) =>
        await Entities.FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken)
        ?? throw new NotFoundException("Liquidacion", id);

    private IQueryable<LiquidacionEntity> BuildQuery() =>
        Entities
            .Include(x => x.TurnoCaja).ThenInclude(t => t.Caja)
            .Include(x => x.TurnoCaja).ThenInclude(t => t.Empleado).ThenInclude(e => e.Persona);

    private static LiquidacionResponse MapToResponse(LiquidacionEntity x) => new()
    {
        Id = x.Id,
        Numero = x.Numero,
        TurnoCajaId = x.TurnoCajaId,
        ArqueoCajaId = x.ArqueoCajaId,
        CajaCodigo = x.TurnoCaja.Caja.Codigo,
        CajaNombre = x.TurnoCaja.Caja.Nombre,
        CajeroNombre = NombreCajero(x.TurnoCaja),
        FechaHoraApertura = x.TurnoCaja.FechaHoraApertura,
        FechaHoraCierre = x.TurnoCaja.FechaHoraCierre,
        FechaHora = x.FechaHora,
        MontoArqueado = x.MontoArqueado,
        MontoRecibido = x.MontoRecibido,
        Diferencia = x.Diferencia,
        Estado = x.Estado,
        Observacion = x.Observacion,
        FechaLiquidacion = x.FechaLiquidacion,
        LiquidadoPor = x.LiquidadoPor,
        MotivoAnulacion = x.MotivoAnulacion,
        Activo = x.Activo,
        FechaCreacion = x.FechaCreacion,
        FechaModificacion = x.FechaModificacion,
        CreadoPor = x.CreadoPor,
        ModificadoPor = x.ModificadoPor
    };

    private static string NombreCajero(TurnoCajaEntity turno)
    {
        var persona = turno.Empleado?.Persona;
        return string.Join(
            " ",
            new[] { persona?.Nombres, persona?.ApellidoPaterno, persona?.ApellidoMaterno }
                .Where(x => !string.IsNullOrWhiteSpace(x)));
    }

    private static string? Normalizar(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static decimal Redondear(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
