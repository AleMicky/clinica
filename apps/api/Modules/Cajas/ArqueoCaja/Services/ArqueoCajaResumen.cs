using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Dtos;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Entity;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.Cobro.Services;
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
using DevolucionCobroEntity = Clinica.Api.Modules.Cajas.DevolucionCobro.Entity.DevolucionCobro;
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

        // Esperado por (método de pago, moneda), en la moneda de cada fila: es lo que el cajero cuenta.
        // Se lleva también su equivalente en moneda base para los totales.
        var esperado = new Dictionary<(int MetodoPagoId, int MonedaId), Acumulado>();

        void Sumar(int metodoPagoId, int monedaId, decimal monto, decimal montoBase, decimal tipoCambio)
        {
            var key = (metodoPagoId, monedaId);
            var actual = esperado.GetValueOrDefault(key) ?? new Acumulado(tipoCambio);
            actual.Monto += monto;
            actual.Base += montoBase;
            esperado[key] = actual;
        }

        // 1. Cobros del turno que retienen dinero (un cobro devuelto sigue habiendo entrado a la caja).
        var cobros = await DbContext
            .Set<CobroEntity>()
            .AsNoTracking()
            .Where(x =>
                x.TurnoCajaId == turno.Id &&
                x.Activo &&
                CobroEfectos.EstadosConDinero.Contains(x.Estado))
            .SelectMany(x => x.Detalles)
            .Where(x => x.Activo)
            .Select(x => new { x.MetodoPagoId, x.MonedaId, x.Monto, x.MontoMonedaBase, x.TipoCambio })
            .ToListAsync(cancellationToken);

        foreach (var c in cobros)
            Sumar(c.MetodoPagoId, c.MonedaId, c.Monto, c.MontoMonedaBase, c.TipoCambio);

        // 2. Devoluciones entregadas desde este turno (aunque el cobro sea de otro turno).
        var devoluciones = await DbContext
            .Set<DevolucionCobroEntity>()
            .AsNoTracking()
            .Where(x => x.TurnoCajaId == turno.Id && x.Activo)
            .Select(x => new { x.MetodoPagoId, x.MonedaId, x.Monto, x.MontoMonedaBase, x.TipoCambio })
            .ToListAsync(cancellationToken);

        foreach (var d in devoluciones)
            Sumar(d.MetodoPagoId, d.MonedaId, -d.Monto, -d.MontoMonedaBase, d.TipoCambio);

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

        // 3. Efectivo: monto inicial y movimientos manuales (los automáticos ya están en los cobros y
        //    devoluciones de arriba, contarlos otra vez duplicaría el importe).
        if (metodoEfectivo is not null)
        {
            if (monedaBase is not null)
                Sumar(metodoEfectivo.Id, monedaBase.Id, turno.MontoInicial, turno.MontoInicial, 1m);

            var manuales = await DbContext.MovimientosCaja
                .AsNoTracking()
                .Where(x =>
                    x.TurnoCajaId == turno.Id &&
                    x.Activo &&
                    !x.EsAutomatico)
                .Select(x => new { x.MonedaId, x.NaturalezaAplicada, x.Monto, x.MontoMonedaBase, x.TipoCambio })
                .ToListAsync(cancellationToken);

            foreach (var m in manuales)
            {
                var signo = m.NaturalezaAplicada == "ENTRADA" ? 1m : -1m;
                Sumar(metodoEfectivo.Id, m.MonedaId, signo * m.Monto, signo * m.MontoMonedaBase, m.TipoCambio);
            }
        }

        var metodoIds = esperado.Keys.Select(k => k.MetodoPagoId).Distinct().ToList();
        var monedaIds = esperado.Keys.Select(k => k.MonedaId).Distinct().ToList();

        var metodos = await DbContext.Set<MetodoPago>()
            .AsNoTracking()
            .Where(x => metodoIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var monedas = await DbContext.Set<Moneda>()
            .AsNoTracking()
            .Where(x => monedaIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var detalles = esperado
            .Select(x => new ArqueoCajaResumenDetalleResponse
            {
                MetodoPagoId = x.Key.MetodoPagoId,
                MetodoPagoNombre = metodos[x.Key.MetodoPagoId].Nombre,
                MonedaId = x.Key.MonedaId,
                MonedaNombre = monedas[x.Key.MonedaId].Nombre,
                MonedaSimbolo = monedas[x.Key.MonedaId].Simbolo,
                MontoEsperado = Redondear(x.Value.Monto),
                TipoCambio = x.Value.TipoCambioEfectivo,
                MontoEsperadoBase = Redondear(x.Value.Base)
            })
            .OrderBy(x => x.MetodoPagoNombre)
            .ThenBy(x => x.MonedaNombre)
            .ToList();

        return new ArqueoCajaResumenResponse
        {
            TurnoCajaId =
                turno.Id,

            TotalEsperado =
                Redondear(
                    detalles.Sum(x => x.MontoEsperadoBase)),

            Detalles =
                detalles
        };
    }

    private sealed class Acumulado(decimal tipoCambioInicial)
    {
        public decimal Monto { get; set; }
        public decimal Base { get; set; }

        /// <summary>Base / monto; si el neto es cero, el tipo de cambio del primer importe.</summary>
        public decimal TipoCambioEfectivo =>
            Monto != 0 ? decimal.Round(Base / Monto, 6) : tipoCambioInicial;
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
