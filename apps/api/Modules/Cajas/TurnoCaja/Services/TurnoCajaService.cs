using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Cajas.TurnoCaja.Mappers;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using static Clinica.Api.Modules.Cajas.TurnoCaja.Services.TurnoCajaConsulta;
using CajaEntity = Clinica.Api.Modules.Cajas.Caja.Entity.Caja;
using EmpleadoEntity = Clinica.Api.Modules.RecursosHumanos.Empleado.Entity.Empleado;
using TurnoCajaEntity = Clinica.Api.Modules.Cajas.TurnoCaja.Entity.TurnoCaja;

namespace Clinica.Api.Modules.Cajas.TurnoCaja.Services;

public sealed class TurnoCajaService(
    AppDbContext dbContext,
    ICurrentUserService currentUserService,
    TurnoCajaConsulta consulta,
    TurnoCajaResumenCierre resumenCierre,
    TurnoCajaValidacion validacion) : ITurnoCajaService
{
    private AppDbContext DbContext { get; } = dbContext;
    private DbSet<TurnoCajaEntity> Entities => DbContext.Set<TurnoCajaEntity>();

    public Task<PagedResult<TurnoCajaResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        int? cajaId = null,
        int? empleadoId = null,
        CancellationToken cancellationToken = default)
        => consulta.ListarAsync(pagination, search, cajaId, empleadoId, cancellationToken);

    public Task<PagedResult<TurnoCajaResponse>> ListarMisTurnosAsync(
        PaginationRequest pagination,
        string? search,
        int? cajaId = null,
        bool? soloPropio = null,
        CancellationToken cancellationToken = default)
        => consulta.ListarMisTurnosAsync(pagination, search, cajaId, soloPropio, cancellationToken);

    public Task<MiSesionTurnoCajaResponse> ObtenerMiSesionAsync(
        CancellationToken cancellationToken = default)
        => consulta.ObtenerMiSesionAsync(cancellationToken);

    public Task<TurnoCajaResponse> ObtenerAsync(int id, CancellationToken cancellationToken = default)
        => consulta.ObtenerAsync(id, cancellationToken);

    public Task<TurnoCajaResponse?> ObtenerTurnoAbiertoEmpleadoAsync(
        int empleadoId,
        CancellationToken cancellationToken = default)
        => consulta.ObtenerTurnoAbiertoEmpleadoAsync(empleadoId, cancellationToken);

    public Task<TurnoCajaResponse?> ObtenerTurnoAbiertoCajaAsync(
        int cajaId,
        CancellationToken cancellationToken = default)
        => consulta.ObtenerTurnoAbiertoCajaAsync(cajaId, cancellationToken);

    public Task<ResumenCierreTurnoCajaResponse> ObtenerResumenCierreAsync(
        int id,
        CancellationToken cancellationToken = default)
        => resumenCierre.ObtenerResumenCierreAsync(id, cancellationToken);

    /// <summary>Abre una transacción Serializable si no hay una en curso; el bloqueo debe comenzar antes de validar.</summary>
    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction?> IniciarTransaccionAsync(
        CancellationToken cancellationToken)
    {
        return DbContext.Database.CurrentTransaction is null
            ? await DbContext.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken)
            : null;
    }

    /// <summary>Un turno con cobros, movimientos o arqueos ya respalda operaciones de dinero.</summary>
    private async Task<bool> TieneOperacionesAsync(int turnoId, CancellationToken cancellationToken)
    {
        return await DbContext.Cobros.AnyAsync(x => x.TurnoCajaId == turnoId, cancellationToken) ||
               await DbContext.MovimientosCaja.AnyAsync(x => x.TurnoCajaId == turnoId, cancellationToken) ||
               await DbContext.ArqueosCaja.AnyAsync(x => x.TurnoCajaId == turnoId, cancellationToken);
    }

    private static void RechazarCierreAdministrativo(TurnoCajaRequest request)
    {
        if (request.Estado == EstadoTurnoCaja.Cerrado || request.FechaHoraCierre.HasValue)
        {
            throw new BusinessException(
                "Un turno solo se cierra con su arqueo: use la opción de cerrar turno.");
        }
    }

    public async Task<TurnoCajaResponse> AbrirMiTurnoAsync(
        AbrirMiTurnoCajaRequest request,
        CancellationToken cancellationToken = default)
    {
        var usuarioId = currentUserService.UserId
            ?? throw new UnauthorizedAccessException();

        var empleado = await consulta.ObtenerEmpleadoPorUsuarioIdAsync(
            usuarioId,
            cancellationToken)
            ?? throw new BusinessException(
                "Su usuario no tiene una ficha de empleado activa vinculada para aperturar un turno de caja.");

        return await AbrirAsync(
            new AbrirTurnoCajaRequest
            {
                CajaId = request.CajaId,
                EmpleadoId = empleado.Id,
                MontoInicial = request.MontoInicial,
                Observacion = request.Observacion
            },
            cancellationToken);
    }

    public async Task<TurnoCajaResponse> CrearAsync(CreateTurnoCajaRequest request,
        CancellationToken cancellationToken = default)
    {
        RechazarCierreAdministrativo(request);

        await using var transaction = await IniciarTransaccionAsync(cancellationToken);

        await validacion.ValidarFksAsync(
            request.CajaId,
            request.EmpleadoId,
            cancellationToken);

        await validacion.ValidarUnicoAbiertoAsync(
            request.CajaId,
            null,
            cancellationToken);

        await validacion.ValidarEmpleadoSinTurnoAbiertoAsync(
            request.EmpleadoId,
            null,
            cancellationToken);

        var entity = MapToNewEntity(request);
        entity.Activo = true;

        await Entities.AddAsync(entity, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);

        await CargarNavegacionesAsync(entity, cancellationToken);

        return TurnoCajaConsulta.MapToResponse(entity);
    }

    public async Task<TurnoCajaResponse> AbrirAsync(AbrirTurnoCajaRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.MontoInicial < 0)
        {
            throw new BusinessException(
                "El monto inicial no puede ser negativo.");
        }

        await using var transaction = await IniciarTransaccionAsync(cancellationToken);

        await validacion.ValidarFksAsync(request.CajaId, request.EmpleadoId, cancellationToken);
        await validacion.ValidarUnicoAbiertoAsync(request.CajaId, null, cancellationToken);
        await validacion.ValidarEmpleadoSinTurnoAbiertoAsync(request.EmpleadoId, null, cancellationToken);

        var entity = new TurnoCajaEntity
        {
            CajaId = request.CajaId,
            EmpleadoId = request.EmpleadoId,
            FechaHoraApertura = DateTime.UtcNow,
            MontoInicial = request.MontoInicial,
            ObservacionApertura = string.IsNullOrWhiteSpace(request.Observacion)
                ? null
                : request.Observacion.Trim(),
            Estado = EstadoTurnoCaja.Abierto,
            Activo = true
        };

        await Entities.AddAsync(entity, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        await CargarNavegacionesAsync(entity, cancellationToken);

        return TurnoCajaConsulta.MapToResponse(entity);
    }

    public async Task<TurnoCajaResponse> CerrarAsync(
        int id,
        CerrarTurnoCajaRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await IniciarTransaccionAsync(cancellationToken);

        var entity = await consulta.BuildQuery()
            .FirstOrDefaultAsync(
                x =>
                    x.Id == id &&
                    x.Activo,
                cancellationToken);

        if (entity is null)
            throw CreateNotFoundException(id);

        if (entity.Estado == EstadoTurnoCaja.Cerrado)
        {
            throw new ConflictException(
                "El turno de caja ya se encuentra cerrado.");
        }

        var arqueo = await DbContext.ArqueosCaja
            .AsNoTracking()
            .Where(x =>
                x.TurnoCajaId == id &&
                x.Activo)
            .OrderByDescending(x => x.FechaHora)
            .FirstOrDefaultAsync(cancellationToken);

        if (arqueo is null)
        {
            throw new ConflictException(
                "Debe realizar el arqueo antes de cerrar el turno.");
        }

        var existenMovimientosPosteriores = await DbContext
            .Set<Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.MovimientoCaja>()
            .AsNoTracking()
            .AnyAsync(
                x =>
                    x.TurnoCajaId == id &&
                    x.Activo &&
                    x.FechaHora > arqueo.FechaHora,
                cancellationToken);

        if (existenMovimientosPosteriores)
        {
            throw new ConflictException(
                "Existen movimientos de caja posteriores al arqueo. " +
                "Debe realizar un nuevo arqueo antes de cerrar el turno.");
        }

        var existenCobrosPosteriores = await DbContext.Cobros
            .AsNoTracking()
            .AnyAsync(
                x =>
                    x.TurnoCajaId == id &&
                    x.Activo &&
                    x.FechaHora > arqueo.FechaHora,
                cancellationToken);

        if (existenCobrosPosteriores)
        {
            throw new ConflictException(
                "Existen cobros posteriores al arqueo. " +
                "Debe realizar un nuevo arqueo antes de cerrar el turno.");
        }

        entity.FechaHoraCierre =
            DateTime.UtcNow;

        entity.ObservacionCierre =
            string.IsNullOrWhiteSpace(request.Observacion)
                ? null
                : request.Observacion.Trim();

        entity.Estado =
            EstadoTurnoCaja.Cerrado;

        await DbContext.SaveChangesAsync(
            cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);

        return TurnoCajaConsulta.MapToResponse(entity);
    }

    
    public async Task<TurnoCajaResponse> ActualizarAsync(
        int id,
        UpdateTurnoCajaRequest request,
        CancellationToken cancellationToken = default)
    {
        var entity = await consulta.BuildQuery()
            .FirstOrDefaultAsync(
                x => x.Id == id && x.Activo,
                cancellationToken);

        if (entity is null)
            throw CreateNotFoundException(id);

        if (entity.Estado == EstadoTurnoCaja.Cerrado)
        {
            throw new ConflictException("Un turno cerrado no se puede modificar.");
        }

        RechazarCierreAdministrativo(request);

        await validacion.ValidarFksAsync(
            request.CajaId,
            request.EmpleadoId,
            cancellationToken);

        await validacion.ValidarUnicoAbiertoAsync(
            request.CajaId,
            id,
            cancellationToken);

        await validacion.ValidarEmpleadoSinTurnoAbiertoAsync(
            request.EmpleadoId,
            id,
            cancellationToken);

        var cambiaOrigenDelDinero =
            request.CajaId != entity.CajaId ||
            request.EmpleadoId != entity.EmpleadoId ||
            request.MontoInicial != entity.MontoInicial;

        if (cambiaOrigenDelDinero && await TieneOperacionesAsync(id, cancellationToken))
        {
            throw new ConflictException(
                "No se puede cambiar la caja, el empleado ni el monto inicial de un turno que ya tiene cobros, movimientos o arqueo.");
        }

        MapToExistingEntity(request, entity);
        await DbContext.SaveChangesAsync(cancellationToken);
        await CargarNavegacionesAsync(entity, cancellationToken);
        return TurnoCajaConsulta.MapToResponse(entity);
    }

    public async Task EliminarAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await Entities
            .FirstOrDefaultAsync(
                x => x.Id == id && x.Activo,
                cancellationToken);

        if (entity is null)
            throw CreateNotFoundException(id);

        if (await TieneOperacionesAsync(id, cancellationToken))
        {
            throw new ConflictException(
                "No se puede eliminar un turno que ya tiene cobros, movimientos o arqueo.");
        }

        Entities.Remove(entity);

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    private TurnoCajaEntity MapToNewEntity(
        CreateTurnoCajaRequest request)
    {
        var entity = TurnoCajaMapper.ToEntity(request);
        Normalizar(entity, request);
        return entity;
    }

    private void MapToExistingEntity(
        UpdateTurnoCajaRequest request,
        TurnoCajaEntity entity)
    {
        TurnoCajaMapper.UpdateEntity(request, entity);
        Normalizar(entity, request);
    }

    private async Task CargarNavegacionesAsync(
        TurnoCajaEntity entity,
        CancellationToken cancellationToken)
    {
        await DbContext.Entry(entity)
            .Reference(x => x.Caja).LoadAsync(cancellationToken);
        await DbContext.Entry(entity)
            .Reference(x => x.Empleado).LoadAsync(cancellationToken);
        await DbContext.Entry(entity.Empleado)
            .Reference(x => x.Persona).LoadAsync(cancellationToken);
    }

    private static void Normalizar(
        TurnoCajaEntity entity,
        TurnoCajaRequest request)
    {
        if (request.FechaHoraCierre.HasValue)
            entity.Estado = EstadoTurnoCaja.Cerrado;
    }

}