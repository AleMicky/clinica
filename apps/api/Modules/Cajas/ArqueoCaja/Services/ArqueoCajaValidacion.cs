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

/// <summary>Validaciones de los detalles contados de un arqueo.</summary>
public sealed class ArqueoCajaValidacion(AppDbContext dbContext)
{
    private AppDbContext DbContext { get; } = dbContext;

    internal static void ValidarDetallesContraResumen(
        IReadOnlyCollection<ArqueoCajaDetalleRequest> detalles,
        IReadOnlyCollection<ArqueoCajaResumenDetalleResponse> resumen)
    {
        var esperados = resumen
            .Select(x => new DetalleKey(
                x.MetodoPagoId,
                x.MonedaId))
            .ToHashSet();

        var enviados = detalles
            .Select(x => new DetalleKey(
                x.MetodoPagoId,
                x.MonedaId))
            .ToHashSet();

        var faltantes = esperados
            .Except(enviados)
            .ToList();

        if (faltantes.Count > 0)
        {
            throw new ConflictException(
                "Debe registrar el monto contado de todos los métodos de pago del arqueo.");
        }

        var adicionales = enviados
            .Except(esperados)
            .ToList();

        if (adicionales.Count > 0)
        {
            throw new ConflictException(
                "El arqueo contiene métodos de pago o monedas que no corresponden al turno.");
        }
    }

    public async Task ValidarMetodosPagoAsync(
        IReadOnlyCollection<ArqueoCajaDetalleRequest> detalles,
        CancellationToken cancellationToken)
    {
        var ids = detalles
            .Select(x => x.MetodoPagoId)
            .Distinct()
            .ToList();

        var existentes = await DbContext
            .Set<MetodoPago>()
            .AsNoTracking()
            .Where(x =>
                ids.Contains(x.Id) &&
                x.Activo)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        var faltante = ids
            .Except(existentes)
            .FirstOrDefault();

        if (faltante != default)
        {
            throw new NotFoundException(
                "MetodoPago",
                faltante);
        }
    }

    public async Task ValidarMonedasAsync(
        IReadOnlyCollection<ArqueoCajaDetalleRequest> detalles,
        CancellationToken cancellationToken)
    {
        var ids = detalles
            .Select(x => x.MonedaId)
            .Distinct()
            .ToList();

        var existentes = await DbContext
            .Set<Moneda>()
            .AsNoTracking()
            .Where(x =>
                ids.Contains(x.Id) &&
                x.Activo)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        var faltante = ids
            .Except(existentes)
            .FirstOrDefault();

        if (faltante != default)
        {
            throw new NotFoundException(
                "Moneda",
                faltante);
        }
    }

    internal static void ValidarDetallesDuplicados(
        IReadOnlyCollection<ArqueoCajaDetalleRequest> detalles)
    {
        var duplicado = detalles
            .GroupBy(x => new
            {
                x.MetodoPagoId,
                x.MonedaId
            })
            .FirstOrDefault(x => x.Count() > 1);

        if (duplicado is not null)
        {
            throw new ConflictException(
                "No puede registrar dos detalles con el mismo método de pago y moneda.");
        }
    }

    private readonly record struct DetalleKey(
        int MetodoPagoId,
        int MonedaId);
}
