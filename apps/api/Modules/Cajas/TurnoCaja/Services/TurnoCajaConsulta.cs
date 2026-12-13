using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using CajaEntity = Clinica.Api.Modules.Cajas.Caja.Entity.Caja;
using EmpleadoEntity = Clinica.Api.Modules.RecursosHumanos.Empleado.Entity.Empleado;
using TurnoCajaEntity = Clinica.Api.Modules.Cajas.TurnoCaja.Entity.TurnoCaja;
using static Clinica.Api.Modules.Cajas.TurnoCaja.Services.TurnoCajaConsulta;

namespace Clinica.Api.Modules.Cajas.TurnoCaja.Services;

/// <summary>Consulta, filtros, sesión del usuario y mapeo de turnos de caja.</summary>
public sealed class TurnoCajaConsulta(
    AppDbContext dbContext,
    ICurrentUserService currentUserService)
{
    private AppDbContext DbContext { get; } = dbContext;
    private DbSet<TurnoCajaEntity> Entities => DbContext.Set<TurnoCajaEntity>();

    public async Task<PagedResult<TurnoCajaResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        int? cajaId = null,
        int? empleadoId = null,
        CancellationToken cancellationToken = default)
    {
        var query = BuildQuery()
            .AsNoTracking()
            .Where(x => x.Activo);

        if (cajaId.HasValue && cajaId.Value > 0)
        {
            query = query.Where(x => x.CajaId == cajaId.Value);
        }

        if (empleadoId.HasValue && empleadoId.Value > 0)
        {
            query = query.Where(x => x.EmpleadoId == empleadoId.Value);
        }

        var normalizedSearch = string.IsNullOrWhiteSpace(search)
            ? null
            : search.Trim();

        query = ApplySearch(query, normalizedSearch);
        var totalItems = await query.CountAsync(cancellationToken);
        var offset = (pagination.ValidPage - 1) * pagination.ValidPageSize;
        var entities = await ApplyOrder(query)
            .Skip(offset)
            .Take(pagination.ValidPageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<TurnoCajaResponse>(
            MapToResponseList(entities),
            pagination.ValidPage,
            pagination.ValidPageSize,
            totalItems);
    }

    public async Task<PagedResult<TurnoCajaResponse>> ListarMisTurnosAsync(
        PaginationRequest pagination,
        string? search,
        int? cajaId = null,
        bool? soloPropio = null,
        CancellationToken cancellationToken = default)
    {
        var usuarioId = currentUserService.UserId
            ?? throw new UnauthorizedAccessException();

        var esAdministrador = EsUsuarioAdministrador();
        var query = BuildQuery()
            .AsNoTracking()
            .Where(x => x.Activo);

        if (!esAdministrador || soloPropio == true)
        {
            var empleado = await ObtenerEmpleadoPorUsuarioIdAsync(
                usuarioId,
                cancellationToken);

            if (empleado is null)
            {
                if (!esAdministrador)
                {
                    return new PagedResult<TurnoCajaResponse>(
                        [],
                        pagination.ValidPage,
                        pagination.ValidPageSize,
                        0);
                }
            }
            else
            {
                query = query.Where(x => x.EmpleadoId == empleado.Id);
            }
        }

        if (cajaId.HasValue && cajaId.Value > 0)
        {
            query = query.Where(x => x.CajaId == cajaId.Value);
        }

        var normalizedSearch = string.IsNullOrWhiteSpace(search)
            ? null
            : search.Trim();

        query = ApplySearch(query, normalizedSearch);
        var totalItems = await query.CountAsync(cancellationToken);
        var offset = (pagination.ValidPage - 1) * pagination.ValidPageSize;
        var entities = await ApplyOrder(query)
            .Skip(offset)
            .Take(pagination.ValidPageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<TurnoCajaResponse>(
            MapToResponseList(entities),
            pagination.ValidPage,
            pagination.ValidPageSize,
            totalItems);
    }

    public async Task<MiSesionTurnoCajaResponse> ObtenerMiSesionAsync(
        CancellationToken cancellationToken = default)
    {
        var usuarioId = currentUserService.UserId
            ?? throw new UnauthorizedAccessException();

        var usuario = await DbContext.Users
            .AsNoTracking()
            .Include(x => x.Persona)
            .FirstOrDefaultAsync(x => x.Id == usuarioId, cancellationToken)
            ?? throw new UnauthorizedAccessException();

        var esAdministrador = EsUsuarioAdministrador();
        var empleado = await ObtenerEmpleadoPorUsuarioIdAsync(
            usuarioId,
            cancellationToken);

        var nombreCompletoUsuario = usuario.Persona is not null
            ? string.Join(" ",
                new[]
                {
                    usuario.Persona.Nombres,
                    usuario.Persona.ApellidoPaterno,
                    usuario.Persona.ApellidoMaterno
                }.Where(x => !string.IsNullOrWhiteSpace(x)))
            : usuario.UserName ?? string.Empty;

        TurnoCajaResponse? turnoAbierto = null;
        if (empleado is not null)
        {
            turnoAbierto = await ObtenerTurnoAbiertoEmpleadoAsync(
                empleado.Id,
                cancellationToken);
        }

        return new MiSesionTurnoCajaResponse
        {
            UsuarioId = usuario.Id,
            UserName = usuario.UserName ?? string.Empty,
            NombreCompleto = nombreCompletoUsuario,
            EsAdministrador = esAdministrador,
            Empleado = MapEmpleadoInfo(empleado),
            TurnoAbierto = turnoAbierto
        };
    }

    public async Task<TurnoCajaResponse> ObtenerAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await BuildQuery()
            .AsNoTracking()
            .Where(x => x.Activo)
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        return entity is null ? throw CreateNotFoundException(id) : MapToResponse(entity);
    }

    public async Task<TurnoCajaResponse?> ObtenerTurnoAbiertoEmpleadoAsync(int empleadoId,
        CancellationToken cancellationToken = default)
    {
        var entity = await BuildQuery()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x =>
                    x.EmpleadoId == empleadoId &&
                    x.Estado == EstadoTurnoCaja.Abierto &&
                    x.Activo,
                cancellationToken);

        return entity is null
            ? null
            : MapToResponse(entity);
    }

    public async Task<TurnoCajaResponse?> ObtenerTurnoAbiertoCajaAsync(
        int cajaId,
        CancellationToken cancellationToken = default)
    {
        var entity = await BuildQuery()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x =>
                    x.CajaId == cajaId &&
                    x.Estado == EstadoTurnoCaja.Abierto &&
                    x.Activo,
                cancellationToken);

        return entity is null
            ? null
            : MapToResponse(entity);
    }

    internal IQueryable<TurnoCajaEntity> BuildQuery()
    {
        return Entities
            .Include(x => x.Caja)
            .Include(x => x.Empleado).ThenInclude(e => e.Persona);
    }

    internal IQueryable<TurnoCajaEntity> ApplyOrder(
        IQueryable<TurnoCajaEntity> query)
    {
        return query.OrderByDescending(x => x.FechaHoraApertura);
    }

    internal IQueryable<TurnoCajaEntity> ApplySearch(
        IQueryable<TurnoCajaEntity> query,
        string? search)
    {
        if (search is null)
            return query;

        return query.Where(x =>
            x.Caja.Codigo.Contains(search) ||
            x.Caja.Nombre.Contains(search) ||
            x.Empleado.Persona.Nombres.Contains(search) ||
            x.Empleado.Persona.ApellidoPaterno.Contains(search));
    }

    internal static TurnoCajaResponse MapToResponse(
        TurnoCajaEntity entity)
    {
        return new TurnoCajaResponse
        {
            Id = entity.Id,
            Caja = MapCajaInfo(entity.Caja),
            Empleado = MapEmpleadoInfo(entity.Empleado),
            FechaHoraApertura = entity.FechaHoraApertura,
            MontoInicial = entity.MontoInicial,
            ObservacionApertura = entity.ObservacionApertura,
            FechaHoraCierre = entity.FechaHoraCierre,
            ObservacionCierre = entity.ObservacionCierre,
            Estado = entity.Estado,
            Activo = entity.Activo,
            FechaCreacion = entity.FechaCreacion,
            FechaModificacion = entity.FechaModificacion,
            CreadoPor = entity.CreadoPor,
            ModificadoPor = entity.ModificadoPor
        };
    }

    internal static IReadOnlyCollection<TurnoCajaResponse>
        MapToResponseList(IEnumerable<TurnoCajaEntity> entities)
    {
        return entities.Select(MapToResponse).ToList();
    }

    internal static CajaInfo? MapCajaInfo(CajaEntity? caja)
    {
        if (caja is null)
            return null;

        return new CajaInfo
        {
            Id = caja.Id,
            Codigo = caja.Codigo,
            Nombre = caja.Nombre
        };
    }

    internal static EmpleadoInfo? MapEmpleadoInfo(EmpleadoEntity? empleado)
    {
        if (empleado is null)
            return null;

        var nombreCompleto = string.Join(" ",
            new[]
            {
                empleado.Persona?.Nombres,
                empleado.Persona?.ApellidoPaterno,
                empleado.Persona?.ApellidoMaterno
            }.Where(x => !string.IsNullOrWhiteSpace(x)));

        return new EmpleadoInfo
        {
            Id = empleado.Id,
            CodigoEmpleado = empleado.CodigoEmpleado,
            NombreCompleto = nombreCompleto
        };
    }

    internal bool EsUsuarioAdministrador()
    {
        return currentUserService.IsAdministradorCaja;
    }

    public async Task<EmpleadoEntity?> ObtenerEmpleadoPorUsuarioIdAsync(
        int usuarioId,
        CancellationToken cancellationToken)
    {
        var personaId = await DbContext.Users
            .AsNoTracking()
            .Where(x => x.Id == usuarioId)
            .Select(x => (int?)x.PersonaId)
            .FirstOrDefaultAsync(cancellationToken);

        if (!personaId.HasValue || personaId.Value <= 0)
            return null;

        return await DbContext.Empleados
            .AsNoTracking()
            .Include(x => x.Persona)
            .FirstOrDefaultAsync(
                x => x.PersonaId == personaId.Value && x.Activo,
                cancellationToken);
    }

    internal static NotFoundException CreateNotFoundException(int id)
    {
        return new NotFoundException(typeof(TurnoCajaEntity).Name, id);
    }
}
