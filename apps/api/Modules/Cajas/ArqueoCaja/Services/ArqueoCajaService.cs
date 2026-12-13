using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Entity;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Mappers;
using static Clinica.Api.Modules.Cajas.ArqueoCaja.Services.ArqueoCajaUtil;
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
using ArqueoCajaEntity = Clinica.Api.Modules.Cajas.ArqueoCaja.Entity.ArqueoCaja;
using CobroEntity = Clinica.Api.Modules.Cajas.Cobro.Entity.Cobro;
using TurnoCajaEntity = Clinica.Api.Modules.Cajas.TurnoCaja.Entity.TurnoCaja;

namespace Clinica.Api.Modules.Cajas.ArqueoCaja.Services;

public sealed class ArqueoCajaService(
    AppDbContext dbContext,
    ArqueoCajaConsulta consulta,
    ArqueoCajaResumen resumenService,
    ArqueoCajaValidacion validacion) : IArqueoCajaService
{
    private AppDbContext DbContext { get; } = dbContext;

    private DbSet<ArqueoCajaEntity> Entities =>
        DbContext.Set<ArqueoCajaEntity>();

    // ============================================================
    // RESUMEN PREVIO
    // ============================================================

    public Task<PagedResult<ArqueoCajaResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search,
        int? turnoCajaId = null,
        bool? soloPropio = null,
        CancellationToken cancellationToken = default)
        => consulta.ListarAsync(pagination, search, turnoCajaId, soloPropio, cancellationToken);

    public Task<ArqueoCajaResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default)
        => consulta.ObtenerAsync(id, cancellationToken);

    public Task<ArqueoCajaResumenResponse> ObtenerResumenAsync(
        int turnoCajaId,
        CancellationToken cancellationToken = default)
        => resumenService.ObtenerResumenAsync(turnoCajaId, cancellationToken);

    // ============================================================
    // REGISTRAR
    // ============================================================

    public async Task<ArqueoCajaResponse> RegistrarAsync(
        RegistrarArqueoCajaRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = DbContext.Database.CurrentTransaction is null
            ? await DbContext.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken)
            : null;

        var turno = await resumenService.ObtenerTurnoAsync(
            request.TurnoCajaId,
            cancellationToken);

        if (turno.Estado != EstadoTurnoCaja.Abierto)
        {
            throw new ConflictException(
                "Solo se puede registrar un arqueo de un turno abierto.");
        }

        if (request.Detalles.Count == 0)
        {
            throw new ConflictException(
                "Debe registrar al menos un detalle de arqueo.");
        }

        ArqueoCajaValidacion.ValidarDetallesDuplicados(
            request.Detalles);

        await validacion.ValidarMetodosPagoAsync(
            request.Detalles,
            cancellationToken);

        await validacion.ValidarMonedasAsync(
            request.Detalles,
            cancellationToken);

        var resumen =
            await ObtenerResumenAsync(
                turno.Id,
                cancellationToken);

        ArqueoCajaValidacion.ValidarDetallesContraResumen(
            request.Detalles,
            resumen.Detalles);

        var entity =
            ArqueoCajaMapper.ToEntity(request);

        entity.FechaHora =
            DateTime.UtcNow;

        entity.Activo =
            true;

        entity.Observacion =
            NormalizarOpcional(
                request.Observacion);

        entity.Detalles = request.Detalles
            .Select(requestDetalle =>
            {
                var esperado = resumen.Detalles
                    .First(x =>
                        x.MetodoPagoId ==
                        requestDetalle.MetodoPagoId &&

                        x.MonedaId ==
                        requestDetalle.MonedaId);

                var montoEsperado =
                    Redondear(esperado.MontoEsperado);

                var montoContado =
                    Redondear(requestDetalle.MontoContado);

                return new DetalleArqueoCaja
                {
                    MetodoPagoId =
                        requestDetalle.MetodoPagoId,

                    MonedaId =
                        requestDetalle.MonedaId,

                    MontoEsperado =
                        montoEsperado,

                    MontoContado =
                        montoContado,

                    Diferencia =
                        Redondear(
                            montoContado -
                            montoEsperado),

                    Activo =
                        true
                };
            })
            .ToList();

        CalcularTotales(entity, resumen.Detalles);

        // Un nuevo arqueo reemplaza al vigente (queda anulado como historial): se repite cuando algo
        // cambió después de contar.
        var anteriores = await Entities
            .Where(x =>
                x.TurnoCajaId == turno.Id &&
                x.Activo)
            .ToListAsync(cancellationToken);

        foreach (var anterior in anteriores)
            anterior.Activo = false;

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
    // CALCULAR TOTALES
    // ============================================================

    /// <summary>
    /// Las filas se cuentan en su moneda, pero los totales del arqueo van en moneda base: cada fila se
    /// convierte con el tipo de cambio del resumen (el de los cobros que la originaron).
    /// </summary>
    private static void CalcularTotales(
        ArqueoCajaEntity entity,
        IReadOnlyCollection<ArqueoCajaResumenDetalleResponse> resumen)
    {
        var tipoCambio = resumen.ToDictionary(
            x => (x.MetodoPagoId, x.MonedaId),
            x => x.TipoCambio);

        var detalles = entity.Detalles
            .Where(x => x.Activo)
            .ToList();

        decimal Base(DetalleArqueoCaja d, decimal monto) =>
            Redondear(monto * tipoCambio[(d.MetodoPagoId, d.MonedaId)]);

        entity.TotalEsperado =
            Redondear(
                detalles.Sum(x => Base(x, x.MontoEsperado)));

        entity.TotalContado =
            Redondear(
                detalles.Sum(x => Base(x, x.MontoContado)));

        entity.Diferencia =
            Redondear(
                entity.TotalContado -
                entity.TotalEsperado);
    }

    // ============================================================
    // TURNO
    // ============================================================


}