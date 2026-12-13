using Clinica.Api.Modules.Cajas.Caja.Entity;
using Clinica.Api.Modules.Cajas.Cobro.Dtos;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.Cobro.Services;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Parametros.MetodoPago.Entity;
using Clinica.Api.Modules.Parametros.Moneda.Entity;
using Clinica.Api.Modules.Recepcion.Admision.Entity;
using Clinica.Api.Modules.Recepcion.Admision.Enums;
using Clinica.Api.Modules.Recepcion.Pacientes.Entity;
using Clinica.Api.Modules.RecursosHumanos.Empleado.Entity;
using Clinica.Api.Modules.Seguridad.Personas.Entity;
using Clinica.Api.Modules.Seguridad.Usuarios.Entity;
using Clinica.Api.Modules.Ventas.Venta.Entity;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Cajas;

public sealed class CobroTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private sealed record Escenario(
        int CajaId,
        int TurnoId,
        int VentaId,
        int VentaPagadorId,
        int MetodoPagoId,
        int MonedaId);

    /// <summary>Caja con turno abierto y una venta de 100.00 con un único pagador.</summary>
    private async Task<Escenario> CrearEscenarioAsync(decimal montoVenta = 100m)
    {
        await MaestrosData.SembrarAsync(_app);
        var db = _app.Db;

        var persona = new Persona
        {
            Nombres = "Ana",
            ApellidoPaterno = "Cajera",
            TipoDocumento = "CI",
            NumeroDocumento = "1234567"
        };
        db.Personas.Add(persona);
        await db.SaveChangesAsync();

        var empleado = new Empleado { PersonaId = persona.Id };
        var caja = new Caja { Codigo = "CAJA-01", Nombre = "Caja principal" };
        var moneda = await db.Monedas.SingleAsync(m => m.EsBase);
        var metodo = await db.MetodosPago.SingleAsync(m => m.Codigo == "EFECTIVO");
        db.Users.Add(new Usuario
        {
            UserName = "ana",
            Email = "ana@clinica.local",
            PersonaId = persona.Id,
            Activo = true
        });
        db.AddRange(empleado, caja);
        await db.SaveChangesAsync();

        var pacientePersona = new Persona
        {
            Nombres = "Pedro",
            ApellidoPaterno = "Paciente",
            TipoDocumento = "CI",
            NumeroDocumento = "7654321"
        };
        db.Personas.Add(pacientePersona);
        await db.SaveChangesAsync();

        var paciente = new Paciente { NumeroHistoriaClinica = "HC-0001", PersonaId = pacientePersona.Id };
        db.Pacientes.Add(paciente);
        await db.SaveChangesAsync();

        var admision = new Admision
        {
            Numero = "ADM-000001",
            PacienteId = paciente.Id,
            RecepcionistaId = empleado.Id,
            FechaHora = DateTime.UtcNow,
            Estado = EstadoAdmision.Confirmada
        };
        db.Admisiones.Add(admision);
        await db.SaveChangesAsync();

        var turno = new TurnoCaja
        {
            CajaId = caja.Id,
            EmpleadoId = empleado.Id,
            FechaHoraApertura = DateTime.UtcNow,
            MontoInicial = 0m,
            Estado = EstadoTurnoCaja.Abierto
        };
        var venta = new Venta
        {
            Numero = "VEN-000001",
            AdmisionId = admision.Id,
            PacienteId = paciente.Id,
            VendedorId = empleado.Id,
            MonedaId = moneda.Id,
            Fecha = DateTime.UtcNow,
            Subtotal = montoVenta,
            Total = montoVenta,
            Estado = EstadoVenta.PendienteCobro
        };
        var pagador = new VentaPagador
        {
            Venta = venta,
            Tipo = TipoPagador.Paciente,
            Monto = montoVenta,
            Estado = EstadoVentaPagador.Pendiente
        };
        db.AddRange(turno, venta, pagador);
        await db.SaveChangesAsync();

        return new Escenario(caja.Id, turno.Id, venta.Id, pagador.Id, metodo.Id, moneda.Id);
    }

    private static ConfirmarCobroRequest Pago(Escenario e, decimal monto) => new()
    {
        Detalles =
        [
            new CobroDetalleRequest
            {
                MetodoPagoId = e.MetodoPagoId,
                MonedaId = e.MonedaId,
                Monto = monto
            }
        ]
    };

    private Task<CobroResponse> GenerarAsync(Escenario e) =>
        _app.Get<ICobroService>().GenerarDesdeVentaAsync(
            new GenerarCobroDesdeVentaRequest { VentaPagadorId = e.VentaPagadorId, CajaId = e.CajaId });

    private async Task<(EstadoVentaPagador Pagador, EstadoVenta Venta)> EstadosAsync(Escenario e)
    {
        _app.Db.ChangeTracker.Clear();
        var pagador = await _app.Db.Set<VentaPagador>()
            .Include(x => x.Venta)
            .SingleAsync(x => x.Id == e.VentaPagadorId);
        return (pagador.Estado, pagador.Venta.Estado);
    }

    private Task<List<Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.MovimientoCaja>> MovimientosAsync() =>
        _app.Db.MovimientosCaja.AsNoTracking().ToListAsync();

    [Fact]
    public async Task Generar_cobro_crea_un_cobro_registrado_en_el_turno_abierto()
    {
        var e = await CrearEscenarioAsync();

        var cobro = await GenerarAsync(e);

        Assert.Equal(EstadoCobro.Registrado, cobro.Estado);
        Assert.Equal(0m, cobro.Total);
        Assert.Equal(e.TurnoId, cobro.TurnoCaja?.Id);
    }

    [Fact]
    public async Task Generar_cobro_dos_veces_devuelve_el_mismo_cobro_pendiente()
    {
        var e = await CrearEscenarioAsync();

        var primero = await GenerarAsync(e);
        var segundo = await GenerarAsync(e);

        Assert.Equal(primero.Id, segundo.Id);
        Assert.Equal(1, await _app.Db.Set<Clinica.Api.Modules.Cajas.Cobro.Entity.Cobro>().CountAsync());
    }

    [Fact]
    public async Task No_se_puede_generar_cobro_si_la_caja_no_tiene_turno_abierto()
    {
        var e = await CrearEscenarioAsync();
        var turno = await _app.Db.Set<TurnoCaja>().SingleAsync();
        turno.Estado = EstadoTurnoCaja.Cerrado;
        await _app.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<ConflictException>(() => GenerarAsync(e));
    }

    [Fact]
    public async Task Confirmar_pago_total_marca_pagada_la_venta_y_registra_el_ingreso_en_caja()
    {
        var e = await CrearEscenarioAsync(100m);
        var cobro = await GenerarAsync(e);

        var confirmado = await _app.Get<ICobroService>().ConfirmarAsync(cobro.Id, Pago(e, 100m));

        Assert.Equal(EstadoCobro.Confirmado, confirmado.Estado);
        Assert.Equal(100m, confirmado.Total);

        var (pagador, venta) = await EstadosAsync(e);
        Assert.Equal(EstadoVentaPagador.Pagado, pagador);
        Assert.Equal(EstadoVenta.Pagada, venta);

        var movimiento = Assert.Single(await MovimientosAsync());
        Assert.Equal(100m, movimiento.Monto);
        Assert.Equal("ENTRADA", movimiento.NaturalezaAplicada);
        Assert.Equal(confirmado.Numero, movimiento.Referencia);
    }

    [Fact]
    public async Task Un_pago_parcial_deja_la_venta_parcialmente_pagada_y_permite_cobrar_el_saldo()
    {
        var e = await CrearEscenarioAsync(100m);
        var service = _app.Get<ICobroService>();

        var primero = await GenerarAsync(e);
        await service.ConfirmarAsync(primero.Id, Pago(e, 40m));

        var (pagador, venta) = await EstadosAsync(e);
        Assert.Equal(EstadoVentaPagador.ParcialmentePagado, pagador);
        Assert.Equal(EstadoVenta.ParcialmentePagada, venta);

        var segundo = await GenerarAsync(e);
        Assert.NotEqual(primero.Id, segundo.Id);
        await service.ConfirmarAsync(segundo.Id, Pago(e, 60m));

        var (pagadorFinal, ventaFinal) = await EstadosAsync(e);
        Assert.Equal(EstadoVentaPagador.Pagado, pagadorFinal);
        Assert.Equal(EstadoVenta.Pagada, ventaFinal);
        Assert.Equal(100m, (await MovimientosAsync()).Sum(x => x.Monto));
    }

    [Fact]
    public async Task No_se_puede_cobrar_mas_que_el_saldo_pendiente()
    {
        var e = await CrearEscenarioAsync(100m);
        var cobro = await GenerarAsync(e);

        await Assert.ThrowsAsync<ConflictException>(() =>
            _app.Get<ICobroService>().ConfirmarAsync(cobro.Id, Pago(e, 100.01m)));

        Assert.Empty(await MovimientosAsync());
        var (pagador, _) = await EstadosAsync(e);
        Assert.Equal(EstadoVentaPagador.Pendiente, pagador);
    }

    [Fact]
    public async Task No_se_puede_confirmar_con_monto_cero_ni_sin_formas_de_pago()
    {
        var e = await CrearEscenarioAsync();
        var cobro = await GenerarAsync(e);
        var service = _app.Get<ICobroService>();

        await Assert.ThrowsAsync<ConflictException>(() => service.ConfirmarAsync(cobro.Id, Pago(e, 0m)));
        await Assert.ThrowsAsync<ConflictException>(() =>
            service.ConfirmarAsync(cobro.Id, new ConfirmarCobroRequest { Detalles = [] }));
    }

    [Fact]
    public async Task No_se_puede_confirmar_dos_veces_el_mismo_cobro()
    {
        var e = await CrearEscenarioAsync();
        var cobro = await GenerarAsync(e);
        var service = _app.Get<ICobroService>();

        await service.ConfirmarAsync(cobro.Id, Pago(e, 100m));

        await Assert.ThrowsAsync<ConflictException>(() => service.ConfirmarAsync(cobro.Id, Pago(e, 100m)));
        Assert.Single(await MovimientosAsync());
    }

    [Fact]
    public async Task No_se_puede_confirmar_si_el_turno_ya_fue_cerrado()
    {
        var e = await CrearEscenarioAsync();
        var cobro = await GenerarAsync(e);
        var turno = await _app.Db.Set<TurnoCaja>().SingleAsync();
        turno.Estado = EstadoTurnoCaja.Cerrado;
        await _app.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<ConflictException>(() =>
            _app.Get<ICobroService>().ConfirmarAsync(cobro.Id, Pago(e, 100m)));
    }

    [Fact]
    public async Task Un_metodo_de_pago_inexistente_es_rechazado()
    {
        var e = await CrearEscenarioAsync();
        var cobro = await GenerarAsync(e);

        var request = new ConfirmarCobroRequest
        {
            Detalles = [new CobroDetalleRequest { MetodoPagoId = 999, MonedaId = e.MonedaId, Monto = 10m }]
        };

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _app.Get<ICobroService>().ConfirmarAsync(cobro.Id, request));
    }

    [Fact]
    public async Task Anular_un_cobro_confirmado_reabre_el_saldo_de_la_venta()
    {
        var e = await CrearEscenarioAsync();
        var cobro = await GenerarAsync(e);
        var service = _app.Get<ICobroService>();
        await service.ConfirmarAsync(cobro.Id, Pago(e, 100m));

        var anulado = await service.AnularAsync(
            cobro.Id,
            new AnularCobroRequest { MotivoAnulacion = "Cobro duplicado" });

        Assert.Equal(EstadoCobro.Anulado, anulado.Estado);
        var (pagador, venta) = await EstadosAsync(e);
        Assert.Equal(EstadoVentaPagador.Pendiente, pagador);
        Assert.Equal(EstadoVenta.PendienteCobro, venta);
    }

    [Fact]
    public async Task No_se_puede_anular_dos_veces_un_cobro()
    {
        var e = await CrearEscenarioAsync();
        var cobro = await GenerarAsync(e);
        var service = _app.Get<ICobroService>();
        await service.ConfirmarAsync(cobro.Id, Pago(e, 100m));
        await service.AnularAsync(cobro.Id, new AnularCobroRequest { MotivoAnulacion = "Error" });

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.AnularAsync(cobro.Id, new AnularCobroRequest { MotivoAnulacion = "Otra vez" }));
    }

    [Fact]
    public async Task Anular_un_cobro_confirmado_registra_la_salida_que_revierte_el_ingreso()
    {
        var e = await CrearEscenarioAsync(100m);
        var cobro = await GenerarAsync(e);
        var service = _app.Get<ICobroService>();
        await service.ConfirmarAsync(cobro.Id, Pago(e, 100m));

        await service.AnularAsync(cobro.Id, new AnularCobroRequest { MotivoAnulacion = "Cobro duplicado" });

        var movimientos = (await MovimientosAsync()).OrderBy(x => x.Id).ToList();
        Assert.Equal(["ENTRADA", "SALIDA"], movimientos.Select(x => x.NaturalezaAplicada).ToArray());
        Assert.All(movimientos, m => Assert.Equal(cobro.Numero, m.Referencia));
        Assert.Contains("Cobro duplicado", movimientos[1].Observacion);
    }

    [Fact]
    public async Task Anular_un_cobro_sin_confirmar_no_registra_movimientos_de_caja()
    {
        var e = await CrearEscenarioAsync(100m);
        var cobro = await GenerarAsync(e);

        await _app.Get<ICobroService>().AnularAsync(cobro.Id, new AnularCobroRequest { MotivoAnulacion = "Error" });

        Assert.Empty(await MovimientosAsync());
    }

    [Fact]
    public async Task Anular_exige_motivo()
    {
        var e = await CrearEscenarioAsync(100m);
        var cobro = await GenerarAsync(e);

        await Assert.ThrowsAsync<ConflictException>(() =>
            _app.Get<ICobroService>().AnularAsync(cobro.Id, new AnularCobroRequest { MotivoAnulacion = "  " }));
    }

    [Fact]
    public async Task No_se_anula_un_cobro_de_un_turno_cerrado()
    {
        var e = await CrearEscenarioAsync(100m);
        var cobro = await GenerarAsync(e);
        var service = _app.Get<ICobroService>();
        await service.ConfirmarAsync(cobro.Id, Pago(e, 100m));
        var turno = await _app.Db.TurnosCaja.SingleAsync();
        turno.Estado = EstadoTurnoCaja.Cerrado;
        await _app.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.AnularAsync(cobro.Id, new AnularCobroRequest { MotivoAnulacion = "Tarde" }));
    }

    [Fact]
    public async Task Cobrar_una_venta_de_farmacia_marca_la_dispensacion_como_pagada_y_anular_la_reabre()
    {
        var e = await CrearEscenarioAsync(100m);
        var cobro = await GenerarAsync(e);
        _app.Db.Dispensaciones.Add(new Clinica.Api.Modules.Farmacia.Dispensacion.Entity.Dispensacion
        {
            Numero = "DISP-0001", AlmacenId = 1, ComprobanteCobro = cobro.Numero,
            Estado = Clinica.Api.Modules.Farmacia.Dispensacion.Enums.EstadoDispensacion.PendientePago
        });
        await _app.Db.SaveChangesAsync();
        var service = _app.Get<ICobroService>();

        await service.ConfirmarAsync(cobro.Id, Pago(e, 100m));
        var pagada = await _app.Db.Dispensaciones.AsNoTracking().SingleAsync();
        Assert.Equal(Clinica.Api.Modules.Farmacia.Dispensacion.Enums.EstadoDispensacion.Pagado, pagada.Estado);
        Assert.NotNull(pagada.FechaCobro);
        Assert.Equal(cobro.Numero, pagada.ComprobanteCobro);
        Assert.False(string.IsNullOrWhiteSpace(pagada.MetodoPago));

        await service.AnularAsync(cobro.Id, new AnularCobroRequest { MotivoAnulacion = "Error" });
        var reabierta = await _app.Db.Dispensaciones.AsNoTracking().SingleAsync();
        Assert.Equal(Clinica.Api.Modules.Farmacia.Dispensacion.Enums.EstadoDispensacion.PendientePago, reabierta.Estado);
        Assert.Null(reabierta.FechaCobro);
        Assert.Null(reabierta.MetodoPago);
    }

    [Fact]
    public async Task Anular_un_cobro_dado_de_baja_o_inexistente_es_not_found()
    {
        var e = await CrearEscenarioAsync(100m);
        var cobro = await GenerarAsync(e);
        var entidad = await _app.Db.Cobros.SingleAsync(x => x.Id == cobro.Id);
        entidad.Activo = false;
        await _app.Db.SaveChangesAsync();
        var service = _app.Get<ICobroService>();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.AnularAsync(cobro.Id, new AnularCobroRequest { MotivoAnulacion = "x" }));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.AnularAsync(999, new AnularCobroRequest { MotivoAnulacion = "x" }));
    }
}
