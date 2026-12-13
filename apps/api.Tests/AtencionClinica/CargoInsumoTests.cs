using Clinica.Api.Modules.Almacenes.Almacen.Entity;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.AtencionClinica.CargosInsumo.Dtos;
using Clinica.Api.Modules.AtencionClinica.CargosInsumo.Entity;
using Clinica.Api.Modules.AtencionClinica.CargosInsumo.Services;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Services;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Dtos;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Services;
using Clinica.Api.Modules.Cajas.Cobro.Dtos;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.Cobro.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.AtencionClinica;

/// <summary>Insumos de emergencia/internación: descuento de stock al registrar y cobro pendiente en Caja.</summary>
public sealed class CargoInsumoTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private ICargoInsumoService Cargos => _app.Get<ICargoInsumoService>();
    private IEmergenciaService Emergencias => _app.Get<IEmergenciaService>();

    private sealed record Contexto(EscenarioClinica Clinica, InventarioData Inventario, int AlmacenUrgenciasId);

    /// <summary>Clínica con turno abierto y 10 unidades del producto en el almacén de urgencias.</summary>
    private async Task<Contexto> CrearContextoAsync(bool conTurno = true)
    {
        var clinica = await EscenarioClinica.CrearAsync(_app, conTurnoAbierto: conTurno);
        var inventario = await InventarioData.CrearAsync(_app.Db);

        var urgencias = new Almacen { Codigo = "ALM-URG", Nombre = "Farmacia de Urgencias" };
        _app.Db.Add(urgencias);
        await _app.Db.SaveChangesAsync();

        var movimientos = _app.Get<IMovimientoInventarioService>();
        var entrada = await movimientos.CrearAsync(new CreateMovimientoInventarioRequest
        {
            TipoMovimientoInventarioId = inventario.TipoEntradaId,
            AlmacenId = urgencias.Id,
            FechaMovimiento = DateTime.UtcNow,
            Detalles =
            [
                new MovimientoInventarioDetalleRequest
                {
                    ProductoId = inventario.ProductoId, Cantidad = 10m, CostoUnitario = 2m
                }
            ]
        });
        await movimientos.ConfirmarAsync(entrada.Id);
        return new Contexto(clinica, inventario, urgencias.Id);
    }

    private async Task<EmergenciaResponse> EmergenciaEnAtencionAsync(Contexto c)
    {
        var e = await Emergencias.RegistrarAsync(new RegistrarEmergenciaRequest
        {
            PacienteId = c.Clinica.PacienteId,
            MotivoConsulta = "Trauma"
        });
        return await Emergencias.IniciarAtencionAsync(e.Id);
    }

    private static RegistrarCargoInsumoRequest Insumos(Contexto c, decimal cantidad = 3m) => new()
    {
        Detalles =
        [
            new CargoInsumoDetalleRequest { ProductoId = c.Inventario.ProductoId, Cantidad = cantidad, PrecioUnitario = 10m }
        ]
    };

    private async Task<decimal> StockUrgenciasAsync(Contexto c)
    {
        _app.Db.ChangeTracker.Clear();
        return (await _app.Db.Existencias.SingleAsync(x => x.AlmacenId == c.AlmacenUrgenciasId)).Cantidad;
    }

    private async Task<Clinica.Api.Modules.Cajas.Cobro.Entity.Cobro> CobroAsync()
    {
        _app.Db.ChangeTracker.Clear();
        return await _app.Db.Cobros.Include(x => x.VentaPagador).SingleAsync();
    }

    [Fact]
    public async Task Registrar_descuenta_el_stock_y_deja_el_cobro_pendiente_en_caja()
    {
        var c = await CrearContextoAsync();
        var emergencia = await EmergenciaEnAtencionAsync(c);

        var cargo = await Cargos.RegistrarEnEmergenciaAsync(emergencia.Id, Insumos(c, 3m));

        Assert.StartsWith("CIN", cargo.Numero);
        Assert.Equal(EstadoCargoInsumo.PendienteCobro, cargo.Estado);
        Assert.Equal(30m, cargo.Total);
        Assert.Equal(7m, await StockUrgenciasAsync(c));

        var cobro = await CobroAsync();
        Assert.Equal(EstadoCobro.Registrado, cobro.Estado);
        Assert.Equal(cargo.ComprobanteCobro, cobro.Numero);
        Assert.Equal(30m, cobro.VentaPagador.Monto);

        var detalle = await Emergencias.ObtenerAsync(emergencia.Id);
        Assert.Equal(30m, detalle.InsumosPendientesCobro);
    }

    [Fact]
    public async Task Al_pagar_en_caja_el_cargo_pasa_a_pagado_y_se_puede_cerrar_antes_con_deuda()
    {
        var c = await CrearContextoAsync();
        var emergencia = await EmergenciaEnAtencionAsync(c);
        var cargo = await Cargos.RegistrarEnEmergenciaAsync(emergencia.Id, Insumos(c, 3m));

        // La emergencia se cierra aunque el cobro siga pendiente.
        var cerrada = await Emergencias.CerrarAsync(emergencia.Id,
            new CerrarEmergenciaRequest { Estado = Clinica.Api.Modules.AtencionClinica.Emergencias.Entity.EstadoEmergencia.Alta, Conducta = "Alta" });
        Assert.Equal(30m, cerrada.InsumosPendientesCobro);

        var cobro = await CobroAsync();
        await _app.Get<ICobroService>().ConfirmarAsync(cobro.Id, new ConfirmarCobroRequest
        {
            Detalles =
            [
                new CobroDetalleRequest { MetodoPagoId = c.Clinica.EfectivoId, MonedaId = c.Clinica.MonedaId, Monto = 30m }
            ]
        });

        var lista = await Cargos.ListarPorEmergenciaAsync(emergencia.Id);
        Assert.Equal(EstadoCargoInsumo.Pagado, lista.Single(x => x.Id == cargo.Id).Estado);
        Assert.Equal(0m, (await Emergencias.ObtenerAsync(emergencia.Id)).InsumosPendientesCobro);
    }

    [Fact]
    public async Task Anular_devuelve_el_stock_y_anula_el_cobro_pendiente()
    {
        var c = await CrearContextoAsync();
        var emergencia = await EmergenciaEnAtencionAsync(c);
        var cargo = await Cargos.RegistrarEnEmergenciaAsync(emergencia.Id, Insumos(c, 3m));

        var anulado = await Cargos.AnularAsync(cargo.Id, new AnularCargoInsumoRequest { MotivoAnulacion = "Error de carga" });

        Assert.Equal(EstadoCargoInsumo.Anulado, anulado.Estado);
        Assert.Equal(10m, await StockUrgenciasAsync(c));
        Assert.Equal(EstadoCobro.Anulado, (await CobroAsync()).Estado);
        await Assert.ThrowsAsync<ConflictException>(() =>
            Cargos.AnularAsync(cargo.Id, new AnularCargoInsumoRequest { MotivoAnulacion = "otra vez" }));
    }

    [Fact]
    public async Task No_se_registran_insumos_en_una_emergencia_en_espera_ni_sin_stock_suficiente()
    {
        var c = await CrearContextoAsync();
        var enEspera = await Emergencias.RegistrarAsync(new RegistrarEmergenciaRequest
        {
            PacienteId = c.Clinica.PacienteId, MotivoConsulta = "Dolor"
        });
        await Assert.ThrowsAsync<ConflictException>(() => Cargos.RegistrarEnEmergenciaAsync(enEspera.Id, Insumos(c)));

        await Emergencias.IniciarAtencionAsync(enEspera.Id);
        await Assert.ThrowsAsync<BusinessException>(() => Cargos.RegistrarEnEmergenciaAsync(enEspera.Id, Insumos(c, 50m)));
        Assert.Empty(await Cargos.ListarPorEmergenciaAsync(enEspera.Id));
        Assert.Equal(10m, await StockUrgenciasAsync(c));
    }

    [Fact]
    public async Task Sin_turno_abierto_el_cargo_queda_sin_cobro_y_no_se_puede_enviar_a_caja()
    {
        var c = await CrearContextoAsync(conTurno: false);
        var emergencia = await EmergenciaEnAtencionAsync(c);

        var cargo = await Cargos.RegistrarEnEmergenciaAsync(emergencia.Id, Insumos(c));

        Assert.Null(cargo.ComprobanteCobro);
        Assert.Equal(EstadoCargoInsumo.PendienteCobro, cargo.Estado);
        await Assert.ThrowsAsync<ConflictException>(() => Cargos.EnviarACajaAsync(cargo.Id));
    }

    [Fact]
    public async Task Solo_se_registran_insumos_en_una_internacion_activa()
    {
        var c = await CrearContextoAsync();
        _app.Db.Add(new Almacen { Codigo = "ALM-HOSP", Nombre = "Hospitalización" });
        await _app.Db.SaveChangesAsync();

        var internaciones = _app.Get<IInternacionService>();
        var cama = await internaciones.CrearCamaAsync(new CamaRequest { Codigo = "C-1", Estado = EstadoCama.Disponible });
        var internacion = await internaciones.IngresarAsync(new IngresarInternacionRequest
        {
            AdmisionId = c.Clinica.AdmisionId, CamaId = cama.Id, MotivoIngreso = "Observación"
        });
        await internaciones.DarAltaAsync(internacion.Id, new AltaInternacionRequest { MotivoAlta = "Mejoría" });

        await Assert.ThrowsAsync<ConflictException>(() => Cargos.RegistrarEnInternacionAsync(internacion.Id, Insumos(c)));
    }
}
