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

/// <summary>Resumen previo de un turno: lo esperado por método de pago y moneda.</summary>
public sealed class ArqueoCajaResumen(AppDbContext dbContext)
{
    private AppDbContext DbContext { get; } = dbContext;

    public async Task<ArqueoCajaResumenResponse> ObtenerResumenAsync(
        int turnoCajaId,
        CancellationToken cancellationToken = default)
    {
        var turno = await ObtenerTurnoAsync(
            turnoCajaId,
            cancellationToken);

        if (turno.Estado != EstadoTurnoCaja.Abierto)
        {
            throw new ConflictException(
                "Solo se puede consultar el arqueo de un turno abierto.");
        }

        var detallesCobro = await DbContext
            .Set<CobroEntity>()
            .AsNoTracking()
            .Where(x =>
                x.TurnoCajaId == turno.Id &&
                x.Activo &&
                x.Estado == EstadoCobro.Confirmado)
            .SelectMany(x => x.Detalles)
            .Where(x => x.Activo)
            .Select(x => new
            {
                x.MetodoPagoId,
                MetodoPagoNombre = x.MetodoPago.Nombre,
                MetodoPagoCodigo = x.MetodoPago.Codigo,
                x.MonedaId,
                MonedaNombre = x.Moneda.Nombre,
                MonedaSimbolo = x.Moneda.Simbolo,
                x.MontoMonedaBase
            })
            .ToListAsync(cancellationToken);

        var detalles = detallesCobro
            .GroupBy(x => new
            {
                x.MetodoPagoId,
                x.MetodoPagoNombre,
                x.MetodoPagoCodigo,
                x.MonedaId,
                x.MonedaNombre,
                x.MonedaSimbolo
            })
            .Select(x =>
                new ArqueoCajaResumenDetalleResponse
                {
                    MetodoPagoId =
                        x.Key.MetodoPagoId,

                    MetodoPagoNombre =
                        x.Key.MetodoPagoNombre,

                    MonedaId =
                        x.Key.MonedaId,

                    MonedaNombre =
                        x.Key.MonedaNombre,

                    MonedaSimbolo =
                        x.Key.MonedaSimbolo,

                    MontoEsperado =
                        Redondear(
                            x.Sum(d => d.MontoMonedaBase))
                })
            .ToList();

        var metodoEfectivo = await DbContext
            .Set<MetodoPago>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x =>
                    x.Codigo == "EFECTIVO" &&
                    x.Activo,
                cancellationToken);

        var monedaBase = await DbContext
            .Set<Moneda>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x =>
                    x.EsBase &&
                    x.Activo,
                cancellationToken);

        if (metodoEfectivo is not null &&
            monedaBase is not null)
        {
            var efectivo = detalles
                .FirstOrDefault(x =>
                    x.MetodoPagoId == metodoEfectivo.Id &&
                    x.MonedaId == monedaBase.Id);

            if (efectivo is not null)
            {
                detalles.Remove(efectivo);

                detalles.Add(
                    efectivo with
                    {
                        MontoEsperado =
                            Redondear(
                                efectivo.MontoEsperado +
                                turno.MontoInicial)
                    });
            }
            else
            {
                detalles.Add(
                    new ArqueoCajaResumenDetalleResponse
                    {
                        MetodoPagoId =
                            metodoEfectivo.Id,

                        MetodoPagoNombre =
                            metodoEfectivo.Nombre,

                        MonedaId =
                            monedaBase.Id,

                        MonedaNombre =
                            monedaBase.Nombre,

                        MonedaSimbolo =
                            monedaBase.Simbolo,

                        MontoEsperado =
                            Redondear(turno.MontoInicial)
                    });
            }
        }

        detalles = detalles
            .OrderBy(x => x.MetodoPagoNombre)
            .ThenBy(x => x.MonedaNombre)
            .ToList();

        return new ArqueoCajaResumenResponse
        {
            TurnoCajaId =
                turno.Id,

            TotalEsperado =
                Redondear(
                    detalles.Sum(x => x.MontoEsperado)),

            Detalles =
                detalles
        };
    }

    public async Task<TurnoCajaEntity> ObtenerTurnoAsync(
        int turnoCajaId,
        CancellationToken cancellationToken)
    {
        var turno = await DbContext
            .Set<TurnoCajaEntity>()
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
}
