using Clinica.Api.Shared.Constants;
using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Services;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Dtos;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Entity;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Mappers;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Parametros.Moneda.Dtos;
using Clinica.Api.Modules.Parametros.Moneda.Entity;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Excel;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using MovimientoCajaEntity =
    Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.MovimientoCaja;
using TurnoCajaEntity =
    Clinica.Api.Modules.Cajas.TurnoCaja.Entity.TurnoCaja;

namespace Clinica.Api.Modules.Cajas.MovimientoCaja.Services;

public sealed class MovimientoCajaService(
    AppDbContext dbContext,
    MovimientoCajaConsulta consulta,
    ICurrentUserService currentUserService,
    ArqueoCajaResumen arqueoResumen) : IMovimientoCajaService
{
    private AppDbContext DbContext { get; } = dbContext;
    private MovimientoCajaConsulta Consulta { get; } = consulta;
    private ICurrentUserService CurrentUserService { get; } = currentUserService;

    private DbSet<MovimientoCajaEntity> Entities =>
        DbContext.Set<MovimientoCajaEntity>();

    // ============================================================
    // LISTAR
    // ============================================================

    public async Task<PagedResult<MovimientoCajaResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        int? turnoCajaId = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        bool? soloPropio = null,
        CancellationToken cancellationToken = default)
    {
        var query = Consulta.ConRelaciones()
            .AsNoTracking()
            .Where(x => x.Activo);

        query = await Consulta.FiltrarAsync(
            query,
            new MovimientoCajaFiltro(search, turnoCajaId, null, fechaDesde, fechaHasta, soloPropio),
            cancellationToken);

        var totalItems =
            await query.CountAsync(cancellationToken);

        var offset =
            (pagination.ValidPage - 1) *
            pagination.ValidPageSize;

        var entities = await MovimientoCajaConsulta.Ordenar(query)
            .Skip(offset)
            .Take(pagination.ValidPageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<MovimientoCajaResponse>(
            MapToResponseList(entities),
            pagination.ValidPage,
            pagination.ValidPageSize,
            totalItems);
    }

    // ============================================================
    // OBTENER
    // ============================================================

    public async Task<MovimientoCajaResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await Consulta.ConRelaciones()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x =>
                    x.Id == id &&
                    x.Activo,
                cancellationToken);

        if (entity is null)
        {
            throw CreateNotFoundException(id);
        }

        return MapToResponse(entity);
    }

    // ============================================================
    // REGISTRAR
    // ============================================================

    public async Task<MovimientoCajaResponse> RegistrarAsync(
        RegistrarMovimientoCajaRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await IniciarTransaccionAsync(cancellationToken);

        var turno = await ObtenerTurnoAsync(
            request.TurnoCajaId,
            cancellationToken);

        if (turno.Estado != EstadoTurnoCaja.Abierto)
        {
            throw new ConflictException(
                "No se pueden registrar movimientos en un turno de caja cerrado.");
        }

        if (!Consulta.EsAdministrador())
        {
            var empleadoId = await Consulta.ObtenerEmpleadoActualIdAsync(cancellationToken);
            if (empleadoId is null || turno.EmpleadoId != empleadoId.Value)
            {
                throw new ConflictException(
                    "Solo puede registrar movimientos en su propio turno de caja activo.");
            }
        }

        var moneda = await ObtenerMonedaAsync(
            request.MonedaId,
            cancellationToken);

        ValidarTipoCambio(
            moneda,
            request.TipoCambio);

        var tipoMovimiento = await ObtenerTipoMovimientoAsync(
            request.TipoMovimientoCajaId,
            cancellationToken);

        var concepto = await ObtenerConceptoMovimientoAsync(
            request.ConceptoMovimientoCajaId,
            cancellationToken);

        if (concepto.TipoMovimientoCajaId != tipoMovimiento.Id)
        {
            throw new ConflictException(
                "El concepto seleccionado no corresponde al tipo de movimiento especificado.");
        }

        var entity =
            MovimientoCajaMapper.ToEntity(request);

        entity.FechaHora =
            DateTime.UtcNow;

        entity.Monto =
            Redondear(request.Monto);

        entity.TipoCambio =
            NormalizarTipoCambio(
                moneda,
                request.TipoCambio);

        entity.MontoMonedaBase =
            CalcularMontoMonedaBase(
                entity.Monto,
                entity.TipoCambio);

        entity.NaturalezaAplicada =
            tipoMovimiento.Naturaleza;

        entity.Referencia =
            NormalizarOpcional(
                request.Referencia);

        entity.Observacion =
            NormalizarOpcional(
                request.Observacion);

        entity.Activo =
            true;

        // Un egreso manual sale del efectivo de la caja: no puede dejarla en negativo.
        if (entity.NaturalezaAplicada == "SALIDA")
        {
            await ValidarEfectivoDisponibleAsync(
                turno.Id,
                entity.MonedaId,
                entity.Monto,
                "El egreso",
                cancellationToken);
        }

        await Entities.AddAsync(
            entity,
            cancellationToken);

        await DbContext.SaveChangesAsync(
            cancellationToken);

        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);

        return await ObtenerAsync(
            entity.Id,
            cancellationToken);
    }

    // ============================================================
    // ELIMINAR
    // ============================================================

    public async Task EliminarAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await IniciarTransaccionAsync(cancellationToken);

        var entity = await Entities
            .Include(x => x.TurnoCaja)
            .FirstOrDefaultAsync(
                x => x.Id == id && x.Activo,
                cancellationToken);

        if (entity is null)
        {
            throw CreateNotFoundException(id);
        }

        if (entity.TurnoCaja.Estado != EstadoTurnoCaja.Abierto)
        {
            throw new ConflictException(
                "No se pueden anular o eliminar movimientos de un turno de caja cerrado.");
        }

        if (!Consulta.EsAdministrador())
        {
            var empleadoId = await Consulta.ObtenerEmpleadoActualIdAsync(cancellationToken);
            if (empleadoId is null || entity.TurnoCaja.EmpleadoId != empleadoId.Value)
            {
                throw new ConflictException(
                    "Solo puede anular movimientos pertenecientes a su propio turno de caja activo.");
            }
        }

        if (entity.EsAutomatico)
        {
            throw new ConflictException(
                "Este movimiento lo generó el sistema por un cobro o una devolución: " +
                "anule el cobro o la devolución que lo originó.");
        }

        // Anular un ingreso manual quita efectivo de la caja.
        if (entity.NaturalezaAplicada == "ENTRADA")
        {
            await ValidarEfectivoDisponibleAsync(
                entity.TurnoCajaId,
                entity.MonedaId,
                entity.Monto,
                "La anulación",
                cancellationToken);
        }

        entity.Activo = false;
        await DbContext.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// Serializable: el chequeo de efectivo disponible y el guardado deben ser atómicos, o dos egresos
    /// simultáneos pasarían los dos la validación y dejarían la caja en negativo.
    /// </summary>
    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction?> IniciarTransaccionAsync(
        CancellationToken cancellationToken)
    {
        return DbContext.Database.CurrentTransaction is null
            ? await DbContext.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken)
            : null;
    }

    /// <summary>Efectivo esperado en la caja (por moneda) frente al importe que se va a sacar.</summary>
    private async Task ValidarEfectivoDisponibleAsync(
        int turnoCajaId,
        int monedaId,
        decimal monto,
        string operacion,
        CancellationToken cancellationToken)
    {
        var resumen = await arqueoResumen.ObtenerResumenAsync(turnoCajaId, cancellationToken);

        var efectivoId = await DbContext.MetodosPago
            .AsNoTracking()
            .Where(x => x.Codigo == "EFECTIVO" && x.Activo)
            .Select(x => (int?)x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var disponible = efectivoId is null
            ? 0m
            : resumen.Detalles
                .Where(d => d.MetodoPagoId == efectivoId && d.MonedaId == monedaId)
                .Sum(d => d.MontoEsperado);

        if (monto > disponible)
        {
            throw new ConflictException(
                $"{operacion} ({monto:N2}) supera el efectivo disponible en la caja ({disponible:N2}).");
        }
    }

    // ============================================================
    // OBTENER TURNO
    // ============================================================

    private async Task<TurnoCajaEntity> ObtenerTurnoAsync(
        int turnoCajaId,
        CancellationToken cancellationToken)
    {
        var turno = await DbContext
            .Set<TurnoCajaEntity>()
            .AsNoTracking()
            .Include(x => x.Caja)
            .Include(x => x.Empleado)
                .ThenInclude(x => x.Persona)
            .FirstOrDefaultAsync(
                x =>
                    x.Id == turnoCajaId &&
                    x.Activo,
                cancellationToken);

        if (turno is null)
        {
            throw new NotFoundException(
                "TurnoCaja",
                turnoCajaId);
        }

        return turno;
    }

    // ============================================================
    // OBTENER MONEDA
    // ============================================================

    private async Task<Moneda> ObtenerMonedaAsync(
        int monedaId,
        CancellationToken cancellationToken)
    {
        var moneda = await DbContext
            .Set<Moneda>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x =>
                    x.Id == monedaId &&
                    x.Activo,
                cancellationToken);

        if (moneda is null)
        {
            throw new NotFoundException(
                "Moneda",
                monedaId);
        }

        return moneda;
    }

    // ============================================================
    // OBTENER TIPO MOVIMIENTO
    // ============================================================

    private async Task<TipoMovimientoCaja> ObtenerTipoMovimientoAsync(
        int tipoMovimientoCajaId,
        CancellationToken cancellationToken)
    {
        var tipo = await DbContext.TiposMovimientoCaja
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x =>
                    x.Id == tipoMovimientoCajaId &&
                    x.Activo,
                cancellationToken);

        if (tipo is null)
        {
            throw new NotFoundException(
                "TipoMovimientoCaja",
                tipoMovimientoCajaId);
        }

        return tipo;
    }

    // ============================================================
    // OBTENER CONCEPTO MOVIMIENTO
    // ============================================================

    private async Task<ConceptoMovimientoCaja> ObtenerConceptoMovimientoAsync(
        int conceptoMovimientoCajaId,
        CancellationToken cancellationToken)
    {
        var concepto = await DbContext.ConceptosMovimientoCaja
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x =>
                    x.Id == conceptoMovimientoCajaId &&
                    x.Activo,
                cancellationToken);

        if (concepto is null)
        {
            throw new NotFoundException(
                "ConceptoMovimientoCaja",
                conceptoMovimientoCajaId);
        }

        return concepto;
    }

    // ============================================================
    // VALIDAR TIPO DE CAMBIO
    // ============================================================

    private static void ValidarTipoCambio(
        Moneda moneda,
        decimal tipoCambio)
    {
        if (tipoCambio <= 0)
        {
            throw new ConflictException(
                "El tipo de cambio debe ser mayor que cero.");
        }

        if (moneda.EsBase &&
            tipoCambio != 1m)
        {
            throw new ConflictException(
                "La moneda base debe utilizar un tipo de cambio igual a 1.");
        }
    }

    // ============================================================
    // NORMALIZAR TIPO CAMBIO
    // ============================================================

    private static decimal NormalizarTipoCambio(
        Moneda moneda,
        decimal tipoCambio)
    {
        if (moneda.EsBase)
            return 1m;

        return decimal.Round(
            tipoCambio,
            6,
            MidpointRounding.AwayFromZero);
    }

    // ============================================================
    // MONTO MONEDA BASE
    // ============================================================

    private static decimal CalcularMontoMonedaBase(
        decimal monto,
        decimal tipoCambio)
    {
        return Redondear(
            monto * tipoCambio);
    }

    // ============================================================
    // BUILD QUERY
    // ============================================================

    // ============================================================
    // MAP RESPONSE
    // ============================================================

    private static MovimientoCajaResponse MapToResponse(
        MovimientoCajaEntity entity)
    {
        return new MovimientoCajaResponse
        {
            Id =
                entity.Id,

            TurnoCaja =
                MapTurnoCajaInfo(
                    entity.TurnoCaja),

            TipoMovimientoCajaId =
                entity.TipoMovimientoCajaId,

            TipoMovimientoCaja =
                new TipoMovimientoCajaInfo
                {
                    Id = entity.TipoMovimientoCaja.Id,
                    Codigo = entity.TipoMovimientoCaja.Codigo,
                    Nombre = entity.TipoMovimientoCaja.Nombre,
                    Naturaleza = entity.TipoMovimientoCaja.Naturaleza
                },

            ConceptoMovimientoCajaId =
                entity.ConceptoMovimientoCajaId,

            ConceptoMovimientoCaja =
                new ConceptoMovimientoCajaInfo
                {
                    Id = entity.ConceptoMovimientoCaja.Id,
                    Codigo = entity.ConceptoMovimientoCaja.Codigo,
                    Nombre = entity.ConceptoMovimientoCaja.Nombre
                },

            FechaHora =
                entity.FechaHora,

            MonedaId =
                entity.MonedaId,

            Moneda =
                MapMonedaInfo(
                    entity.Moneda),

            Monto =
                entity.Monto,

            TipoCambio =
                entity.TipoCambio,

            MontoMonedaBase =
                entity.MontoMonedaBase,

            NaturalezaAplicada =
                entity.NaturalezaAplicada,

            Referencia =
                entity.Referencia,

            Observacion =
                entity.Observacion,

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

    // ============================================================
    // MAP RESPONSE LIST
    // ============================================================

    private static IReadOnlyCollection<MovimientoCajaResponse>
        MapToResponseList(
            IEnumerable<MovimientoCajaEntity> entities)
    {
        return entities
            .Select(MapToResponse)
            .ToList();
    }

    // ============================================================
    // MAP TURNO
    // ============================================================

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
                MapCajaInfo(
                    turno.Caja),

            Empleado =
                MapEmpleadoInfo(
                    turno.Empleado),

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

    // ============================================================
    // MAP CAJA
    // ============================================================

    private static CajaInfo? MapCajaInfo(
        Clinica.Api.Modules.Cajas.Caja.Entity.Caja? caja)
    {
        if (caja is null)
            return null;

        return new CajaInfo
        {
            Id =
                caja.Id,

            Codigo =
                caja.Codigo,

            Nombre =
                caja.Nombre
        };
    }

    // ============================================================
    // MAP EMPLEADO
    // ============================================================

    private static EmpleadoInfo? MapEmpleadoInfo(
        Clinica.Api.Modules.RecursosHumanos.Empleado.Entity.Empleado?
            empleado)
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
            Id =
                empleado.Id,

            CodigoEmpleado =
                empleado.CodigoEmpleado,

            NombreCompleto =
                nombreCompleto
        };
    }

    // ============================================================
    // MAP MONEDA
    // ============================================================

    private static MonedaInfo MapMonedaInfo(
        Moneda moneda)
    {
        return new MonedaInfo
        {
            Id =
                moneda.Id,

            Codigo =
                moneda.Codigo,

            Nombre =
                moneda.Nombre,

            Simbolo =
                moneda.Simbolo
        };
    }

    // ============================================================
    // NORMALIZAR STRING
    // ============================================================

    private static string? NormalizarOpcional(
        string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }

    // ============================================================
    // REDONDEAR
    // ============================================================

    private static decimal Redondear(
        decimal value)
    {
        return decimal.Round(
            value,
            2,
            MidpointRounding.AwayFromZero);
    }

    // ============================================================
    // NOT FOUND
    // ============================================================

    private static NotFoundException CreateNotFoundException(
        int id)
    {
        return new NotFoundException(
            "MovimientoCaja",
            id);
    }
}