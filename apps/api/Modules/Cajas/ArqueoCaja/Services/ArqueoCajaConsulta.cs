using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Entity;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Parametros.MetodoPago.Dtos;
using Clinica.Api.Modules.Parametros.MetodoPago.Entity;
using Clinica.Api.Modules.Parametros.Moneda.Dtos;
using Clinica.Api.Modules.Parametros.Moneda.Entity;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using static Clinica.Api.Modules.Cajas.ArqueoCaja.Services.ArqueoCajaUtil;
using ArqueoCajaEntity = Clinica.Api.Modules.Cajas.ArqueoCaja.Entity.ArqueoCaja;
using CobroEntity = Clinica.Api.Modules.Cajas.Cobro.Entity.Cobro;
using TurnoCajaEntity = Clinica.Api.Modules.Cajas.TurnoCaja.Entity.TurnoCaja;

namespace Clinica.Api.Modules.Cajas.ArqueoCaja.Services;

/// <summary>Consulta, filtros y mapeo de arqueos de caja.</summary>
public sealed class ArqueoCajaConsulta(
    AppDbContext dbContext,
    ICurrentUserService currentUserService)
{
    private AppDbContext DbContext { get; } = dbContext;

    private DbSet<ArqueoCajaEntity> Entities =>
        DbContext.Set<ArqueoCajaEntity>();

    public async Task<PagedResult<ArqueoCajaResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        int? turnoCajaId = null,
        bool? soloPropio = null,
        CancellationToken cancellationToken = default)
    {
        var usuarioId = currentUserService.UserId
            ?? throw new UnauthorizedAccessException();

        var esAdministrador = currentUserService.IsAdministradorCaja;

        var query = BuildQuery()
            .AsNoTracking()
            .Where(x => x.Activo);

        if (!esAdministrador || soloPropio == true)
        {
            var empleadoId = await DbContext.Users
                .AsNoTracking()
                .Where(x => x.Id == usuarioId)
                .Join(
                    DbContext.Empleados.Where(e => e.Activo),
                    usuario => usuario.PersonaId,
                    empleado => empleado.PersonaId,
                    (_, empleado) => empleado.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (empleadoId == 0)
            {
                if (!esAdministrador)
                {
                    return new PagedResult<ArqueoCajaResponse>(
                        [],
                        pagination.ValidPage,
                        pagination.ValidPageSize,
                        0);
                }
            }
            else
            {
                query = query.Where(x => x.TurnoCaja.EmpleadoId == empleadoId);
            }
        }

        if (turnoCajaId.HasValue && turnoCajaId.Value > 0)
        {
            query = query.Where(x => x.TurnoCajaId == turnoCajaId.Value);
        }

        var normalizedSearch =
            string.IsNullOrWhiteSpace(search)
                ? null
                : search.Trim();

        query = ApplySearch(
            query,
            normalizedSearch);

        var totalItems =
            await query.CountAsync(cancellationToken);

        var offset =
            (pagination.ValidPage - 1) *
            pagination.ValidPageSize;

        var entities = await ApplyOrder(query)
            .Skip(offset)
            .Take(pagination.ValidPageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ArqueoCajaResponse>(
            MapToResponseList(entities),
            pagination.ValidPage,
            pagination.ValidPageSize,
            totalItems);
    }

    public async Task<ArqueoCajaResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await BuildQuery()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == id && x.Activo,
                cancellationToken);

        if (entity is null)
            throw CreateNotFoundException(id);

        return MapToResponse(entity);
    }

    private IQueryable<ArqueoCajaEntity> BuildQuery()
    {
        return Entities
            .Include(x => x.TurnoCaja)
                .ThenInclude(x => x.Caja)

            .Include(x => x.TurnoCaja)
                .ThenInclude(x => x.Empleado)
                .ThenInclude(x => x.Persona)

            .Include(x => x.Detalles)
                .ThenInclude(x => x.MetodoPago)

            .Include(x => x.Detalles)
                .ThenInclude(x => x.Moneda);
    }

    private static IQueryable<ArqueoCajaEntity> ApplyOrder(
        IQueryable<ArqueoCajaEntity> query)
    {
        return query
            .OrderByDescending(x => x.FechaHora)
            .ThenByDescending(x => x.Id);
    }

    private static IQueryable<ArqueoCajaEntity> ApplySearch(
        IQueryable<ArqueoCajaEntity> query,
        string? search)
    {
        if (search is null)
            return query;

        return query.Where(x =>
            x.TurnoCaja.Caja.Codigo.Contains(search) ||
            x.TurnoCaja.Caja.Nombre.Contains(search) ||
            (
                x.Observacion != null &&
                x.Observacion.Contains(search)
            ));
    }

    internal static ArqueoCajaResponse MapToResponse(
        ArqueoCajaEntity entity)
    {
        return new ArqueoCajaResponse
        {
            Id = entity.Id,

            TurnoCaja =
                MapTurnoCajaInfo(entity.TurnoCaja),

            FechaHora =
                entity.FechaHora,

            TotalEsperado =
                entity.TotalEsperado,

            TotalContado =
                entity.TotalContado,

            Diferencia =
                entity.Diferencia,

            Observacion =
                entity.Observacion,

            Detalles =
                MapDetalles(
                    entity.Detalles
                        .Where(x => x.Activo)),

            Activo =
                entity.Activo,

            FechaCreacion =
                entity.FechaCreacion,

            FechaModificacion =
                entity.FechaModificacion,

            CreadoPor =
                entity.CreadoPor,

            ModificadoPor =
                entity.ModificadoPor
        };
    }

    private static IReadOnlyCollection<ArqueoCajaResponse>
        MapToResponseList(
            IEnumerable<ArqueoCajaEntity> entities)
    {
        return entities
            .Select(MapToResponse)
            .ToList();
    }

    private static TurnoCajaInfo? MapTurnoCajaInfo(
        TurnoCajaEntity? turno)
    {
        if (turno is null)
            return null;

        return new TurnoCajaInfo
        {
            Id =
                turno.Id,

            Caja =
                MapCajaInfo(turno.Caja),

            Empleado =
                MapEmpleadoInfo(turno.Empleado),

            FechaHoraApertura =
                turno.FechaHoraApertura,

            MontoInicial =
                turno.MontoInicial,

            ObservacionApertura =
                turno.ObservacionApertura,

            FechaHoraCierre =
                turno.FechaHoraCierre,

            ObservacionCierre =
                turno.ObservacionCierre,

            Estado =
                turno.Estado
        };
    }

    private static CajaInfo? MapCajaInfo(
        Clinica.Api.Modules.Cajas.Caja.Entity.Caja? caja)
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

    private static EmpleadoInfo? MapEmpleadoInfo(
        Clinica.Api.Modules.RecursosHumanos.Empleado.Entity.Empleado? empleado)
    {
        if (empleado is null)
            return null;

        var nombreCompleto =
            string.Join(
                " ",
                new[]
                {
                    empleado.Persona?.Nombres,
                    empleado.Persona?.ApellidoPaterno,
                    empleado.Persona?.ApellidoMaterno
                }
                .Where(x =>
                    !string.IsNullOrWhiteSpace(x)));

        return new EmpleadoInfo
        {
            Id = empleado.Id,
            CodigoEmpleado = empleado.CodigoEmpleado,
            NombreCompleto = nombreCompleto
        };
    }

    private static IReadOnlyCollection<ArqueoCajaDetalleResponse>
        MapDetalles(
            IEnumerable<DetalleArqueoCaja> detalles)
    {
        return detalles
            .Select(x =>
                new ArqueoCajaDetalleResponse
                {
                    Id =
                        x.Id,

                    ArqueoCajaId =
                        x.ArqueoCajaId,

                    MetodoPagoId =
                        x.MetodoPagoId,

                    MetodoPago =
                        new MetodoPagoInfo
                        {
                            Id =
                                x.MetodoPago.Id,

                            Codigo =
                                x.MetodoPago.Codigo,

                            Nombre =
                                x.MetodoPago.Nombre
                        },

                    MonedaId =
                        x.MonedaId,

                    Moneda =
                        new MonedaInfo
                        {
                            Id =
                                x.Moneda.Id,

                            Codigo =
                                x.Moneda.Codigo,

                            Nombre =
                                x.Moneda.Nombre,

                            Simbolo =
                                x.Moneda.Simbolo
                        },

                    MontoEsperado =
                        x.MontoEsperado,

                    MontoContado =
                        x.MontoContado,

                    Diferencia =
                        x.Diferencia,

                    Activo =
                        x.Activo,

                    FechaCreacion =
                        x.FechaCreacion,

                    FechaModificacion =
                        x.FechaModificacion,

                    CreadoPor =
                        x.CreadoPor,

                    ModificadoPor =
                        x.ModificadoPor
                })
            .ToList();
    }
}
