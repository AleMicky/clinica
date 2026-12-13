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

/// <summary>Resumen de cierre de un turno: lo esperado frente a lo contado en el último arqueo.</summary>
public sealed class TurnoCajaResumenCierre(AppDbContext dbContext)
{
    private AppDbContext DbContext { get; } = dbContext;
    private DbSet<TurnoCajaEntity> Entities => DbContext.Set<TurnoCajaEntity>();

    public async Task<ResumenCierreTurnoCajaResponse> ObtenerResumenCierreAsync(
    int id,
    CancellationToken cancellationToken = default)
{
    var turno = await Entities
        .AsNoTracking()
        .FirstOrDefaultAsync(
            x =>
                x.Id == id &&
                x.Activo,
            cancellationToken);

    if (turno is null)
        throw CreateNotFoundException(id);

    if (turno.Estado != EstadoTurnoCaja.Abierto)
    {
        throw new ConflictException(
            "El turno de caja no se encuentra abierto.");
    }

    var arqueo = await DbContext.ArqueosCaja
        .AsNoTracking()
        .Include(x => x.Detalles)
            .ThenInclude(x => x.MetodoPago)
        .Include(x => x.Detalles)
            .ThenInclude(x => x.Moneda)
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
            "Existen movimientos posteriores al arqueo. " +
            "Debe realizar nuevamente el arqueo.");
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
            "Debe realizar nuevamente el arqueo.");
    }

    return new ResumenCierreTurnoCajaResponse
    {
        TurnoCajaId = turno.Id,

        ArqueoCajaId = arqueo.Id,

        FechaHoraApertura = turno.FechaHoraApertura,

        FechaHoraArqueo = arqueo.FechaHora,

        MontoInicial = turno.MontoInicial,

        TotalEsperado = arqueo.TotalEsperado,

        TotalContado = arqueo.TotalContado,

        Diferencia = arqueo.Diferencia,

        ObservacionArqueo = arqueo.Observacion,

        Detalles = arqueo.Detalles
            .Where(x => x.Activo)
            .Select(x => new ArqueoCajaDetalleResponse
            {
                Id = x.Id,
                ArqueoCajaId = x.ArqueoCajaId,

                MetodoPagoId = x.MetodoPagoId,

                MetodoPago = new()
                {
                    Id = x.MetodoPago.Id,
                    Codigo = x.MetodoPago.Codigo,
                    Nombre = x.MetodoPago.Nombre
                },

                MonedaId = x.MonedaId,

                Moneda = new()
                {
                    Id = x.Moneda.Id,
                    Codigo = x.Moneda.Codigo,
                    Nombre = x.Moneda.Nombre,
                    Simbolo = x.Moneda.Simbolo
                },

                MontoEsperado = x.MontoEsperado,
                MontoContado = x.MontoContado,
                Diferencia = x.Diferencia,

                Activo = x.Activo,
                FechaCreacion = x.FechaCreacion,
                FechaModificacion = x.FechaModificacion,
                CreadoPor = x.CreadoPor,
                ModificadoPor = x.ModificadoPor
            })
            .ToList()
    };
}
}
