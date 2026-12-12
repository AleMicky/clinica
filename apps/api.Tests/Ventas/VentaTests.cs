using Clinica.Api.Modules.Cajas.Cobro.Dtos;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.Cobro.Services;
using Clinica.Api.Modules.Recepcion.Admision.Enums;
using Clinica.Api.Modules.Ventas.Venta.Dtos;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Modules.Ventas.Venta.Rules;
using Clinica.Api.Modules.Ventas.Venta.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Ventas;

public sealed class VentaTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private IVentaService Ventas => _app.Get<IVentaService>();
    private IVentaReporteService Reportes => _app.Get<IVentaReporteService>();

    private static CreateVentaRequest Solicitud(
        EscenarioClinica e,
        decimal cantidad = 2m,
        decimal precio = 50m,
        decimal descuento = 10m,
        decimal? montoPagador = null,
        IReadOnlyCollection<VentaDetalleRequest>? detalles = null,
        IReadOnlyCollection<VentaPagadorRequest>? pagadores = null)
    {
        var total = (cantidad * precio) - descuento;

        return new CreateVentaRequest
        {
            AdmisionId = e.AdmisionId,
            PacienteId = e.PacienteId,
            VendedorId = e.EmpleadoId,
            MonedaId = e.MonedaId,
            Fecha = DateTime.UtcNow,
            Detalles = detalles ??
            [
                new VentaDetalleRequest
                {
                    ServicioId = e.ServicioId,
                    Cantidad = cantidad,
                    PrecioUnitario = precio,
                    Descuento = descuento
                }
            ],
            Pagadores = pagadores ??
            [
                new VentaPagadorRequest { Tipo = TipoPagador.Paciente, Monto = montoPagador ?? total }
            ]
        };
    }

    private Task<VentaResponse> CambiarEstado(int ventaId, EstadoVenta destino, int? cajaId = null) =>
        Ventas.CambiarEstadoAsync(ventaId, new CambiarEstadoVentaRequest { EstadoDestino = destino, CajaId = cajaId });

    // ---------- Creación y cálculo ----------

    [Fact]
    public async Task Crear_calcula_totales_asigna_numero_y_deja_la_venta_pendiente()
    {
        var e = await EscenarioClinica.CrearAsync(_app);

        var venta = await Ventas.CrearAsync(Solicitud(e, cantidad: 2m, precio: 50m, descuento: 10m));

        Assert.Equal(EstadoVenta.Pendiente, venta.Estado);
        Assert.Equal("VTA-000001", venta.Numero);
        Assert.Equal(90m, venta.Total);
        Assert.Equal(90m, Assert.Single(venta.Detalles).Total);
        Assert.Equal(90m, Assert.Single(venta.Pagadores).Monto);
    }

    [Fact]
    public async Task Los_numeros_de_venta_son_consecutivos()
    {
        var e = await EscenarioClinica.CrearAsync(_app);

        var primera = await Ventas.CrearAsync(Solicitud(e));
        var segunda = await Ventas.CrearAsync(Solicitud(e));

        Assert.Equal("VTA-000001", primera.Numero);
        Assert.Equal("VTA-000002", segunda.Numero);
    }

    [Fact]
    public async Task La_suma_de_pagadores_debe_coincidir_con_el_total()
    {
        var e = await EscenarioClinica.CrearAsync(_app);

        var error = await Assert.ThrowsAsync<ConflictException>(() =>
            Ventas.CrearAsync(Solicitud(e, montoPagador: 80m)));

        Assert.Contains("no coincide con el total", error.Message);
    }

    [Fact]
    public async Task Se_puede_repartir_el_total_entre_varios_pagadores()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var solicitud = Solicitud(e, pagadores:
        [
            new VentaPagadorRequest { Tipo = TipoPagador.Paciente, Monto = 40m },
            new VentaPagadorRequest { Tipo = TipoPagador.Paciente, Monto = 50m }
        ]);

        var venta = await Ventas.CrearAsync(solicitud);

        Assert.Equal(2, venta.Pagadores.Count);
        Assert.Equal(90m, venta.Pagadores.Sum(p => p.Monto));
    }

    [Fact]
    public async Task Una_venta_necesita_al_menos_un_detalle_y_un_pagador()
    {
        var e = await EscenarioClinica.CrearAsync(_app);

        await Assert.ThrowsAsync<ConflictException>(() =>
            Ventas.CrearAsync(Solicitud(e, detalles: [], pagadores:
                [new VentaPagadorRequest { Tipo = TipoPagador.Paciente, Monto = 0m }])));

        await Assert.ThrowsAsync<ConflictException>(() =>
            Ventas.CrearAsync(Solicitud(e, pagadores: [])));
    }

    [Fact]
    public async Task Un_servicio_inexistente_es_rechazado()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var detalles = new[]
        {
            new VentaDetalleRequest { ServicioId = 9999, Cantidad = 1m, PrecioUnitario = 10m }
        };

        await Assert.ThrowsAsync<NotFoundException>(() =>
            Ventas.CrearAsync(Solicitud(e, detalles: detalles, montoPagador: 10m)));
    }

    [Fact]
    public async Task No_se_vende_sobre_una_admision_cancelada()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var admision = await _app.Db.Admisiones.SingleAsync(a => a.Id == e.AdmisionId);
        admision.Estado = EstadoAdmision.Cancelada;
        await _app.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<ConflictException>(() => Ventas.CrearAsync(Solicitud(e)));
    }

    [Fact]
    public async Task El_paciente_de_la_venta_debe_ser_el_de_la_admision()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var persona = new Clinica.Api.Modules.Seguridad.Personas.Entity.Persona
        {
            Nombres = "Otro", ApellidoPaterno = "Paciente", TipoDocumento = "CI", NumeroDocumento = "999"
        };
        _app.Db.Personas.Add(persona);
        await _app.Db.SaveChangesAsync();
        var otro = new Clinica.Api.Modules.Recepcion.Pacientes.Entity.Paciente
        {
            NumeroHistoriaClinica = "HC-0002", PersonaId = persona.Id
        };
        _app.Db.Pacientes.Add(otro);
        await _app.Db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<ConflictException>(() =>
            Ventas.CrearAsync(Solicitud(e with { PacienteId = otro.Id })));

        Assert.Contains("no coincide con el paciente de la admisión", error.Message);
    }

    // ---------- Edición y anulación ----------

    [Fact]
    public async Task Solo_se_edita_una_venta_pendiente()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var venta = await Ventas.CrearAsync(Solicitud(e));
        await CambiarEstado(venta.Id, EstadoVenta.PendienteCobro, e.CajaId);

        var edicion = new UpdateVentaRequest
        {
            AdmisionId = e.AdmisionId,
            PacienteId = e.PacienteId,
            VendedorId = e.EmpleadoId,
            MonedaId = e.MonedaId,
            Fecha = DateTime.UtcNow,
            Detalles = Solicitud(e).Detalles,
            Pagadores = Solicitud(e).Pagadores
        };

        await Assert.ThrowsAsync<ConflictException>(() => Ventas.ActualizarAsync(venta.Id, edicion));
    }

    [Fact]
    public async Task Editar_una_venta_pendiente_recalcula_el_total()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var venta = await Ventas.CrearAsync(Solicitud(e));
        var nueva = Solicitud(e, cantidad: 3m, precio: 100m, descuento: 0m);

        var actualizada = await Ventas.ActualizarAsync(venta.Id, new UpdateVentaRequest
        {
            AdmisionId = nueva.AdmisionId,
            PacienteId = nueva.PacienteId,
            VendedorId = nueva.VendedorId,
            MonedaId = nueva.MonedaId,
            Fecha = nueva.Fecha,
            Detalles = nueva.Detalles,
            Pagadores = nueva.Pagadores
        });

        Assert.Equal(300m, actualizada.Total);
        Assert.Equal(300m, actualizada.Pagadores.Sum(p => p.Monto));
    }

    [Fact]
    public async Task Anular_una_venta_la_desactiva_junto_con_sus_pagadores()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var venta = await Ventas.CrearAsync(Solicitud(e));

        await Ventas.EliminarAsync(venta.Id);

        _app.Db.ChangeTracker.Clear();
        var guardada = await _app.Db.Set<Clinica.Api.Modules.Ventas.Venta.Entity.Venta>()
            .Include(v => v.Pagadores)
            .SingleAsync(v => v.Id == venta.Id);

        Assert.Equal(EstadoVenta.Anulada, guardada.Estado);
        Assert.False(guardada.Activo);
        Assert.All(guardada.Pagadores, p => Assert.Equal(EstadoVentaPagador.Anulado, p.Estado));
        await Assert.ThrowsAsync<NotFoundException>(() => Ventas.ObtenerAsync(venta.Id));
    }

    // ---------- Estados ----------

    [Fact]
    public async Task Enviar_a_caja_exige_elegir_una_caja()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var venta = await Ventas.CrearAsync(Solicitud(e));

        await Assert.ThrowsAsync<ConflictException>(() => CambiarEstado(venta.Id, EstadoVenta.PendienteCobro));
    }

    [Fact]
    public async Task Enviar_a_caja_genera_un_cobro_registrado_por_pagador_y_pasa_a_pendiente_de_cobro()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var venta = await Ventas.CrearAsync(Solicitud(e, pagadores:
        [
            new VentaPagadorRequest { Tipo = TipoPagador.Paciente, Monto = 40m },
            new VentaPagadorRequest { Tipo = TipoPagador.Paciente, Monto = 50m }
        ]));

        var enviada = await CambiarEstado(venta.Id, EstadoVenta.PendienteCobro, e.CajaId);

        Assert.Equal(EstadoVenta.PendienteCobro, enviada.Estado);

        var cobros = await _app.Db.Cobros.AsNoTracking().ToListAsync();
        Assert.Equal(2, cobros.Count);
        Assert.All(cobros, c => Assert.Equal(EstadoCobro.Registrado, c.Estado));
    }

    [Fact]
    public async Task Pagada_y_parcialmente_pagada_solo_las_define_el_modulo_de_cobros()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var venta = await Ventas.CrearAsync(Solicitud(e));
        await CambiarEstado(venta.Id, EstadoVenta.PendienteCobro, e.CajaId);

        var error = await Assert.ThrowsAsync<ConflictException>(() => CambiarEstado(venta.Id, EstadoVenta.Pagada));

        Assert.Contains("módulo de cobros", error.Message);
    }

    [Fact]
    public async Task No_se_permiten_transiciones_fuera_de_la_tabla()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var venta = await Ventas.CrearAsync(Solicitud(e));

        await Assert.ThrowsAsync<ConflictException>(() => CambiarEstado(venta.Id, EstadoVenta.Pagada));
    }

    [Fact]
    public async Task Una_venta_anulada_no_admite_mas_cambios_de_estado()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var venta = await Ventas.CrearAsync(Solicitud(e));
        await CambiarEstado(venta.Id, EstadoVenta.Anulada);

        await Assert.ThrowsAsync<ConflictException>(() =>
            CambiarEstado(venta.Id, EstadoVenta.PendienteCobro, e.CajaId));
    }

    [Fact]
    public async Task Cobrar_la_totalidad_deja_la_venta_pagada_y_cobrar_una_parte_parcialmente_pagada()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var venta = await Ventas.CrearAsync(Solicitud(e)); // 90.00
        await CambiarEstado(venta.Id, EstadoVenta.PendienteCobro, e.CajaId);
        var cobro = await _app.Db.Cobros.AsNoTracking().SingleAsync();

        await _app.Get<ICobroService>().ConfirmarAsync(cobro.Id, new ConfirmarCobroRequest
        {
            Detalles = [new CobroDetalleRequest { MetodoPagoId = e.EfectivoId, MonedaId = e.MonedaId, Monto = 30m }]
        });
        Assert.Equal(EstadoVenta.ParcialmentePagada, (await Ventas.ObtenerAsync(venta.Id)).Estado);

        var segundo = await _app.Get<ICobroService>().GenerarDesdeVentaAsync(new GenerarCobroDesdeVentaRequest
        {
            VentaPagadorId = (await Ventas.ObtenerAsync(venta.Id)).Pagadores.Single().Id,
            CajaId = e.CajaId
        });
        await _app.Get<ICobroService>().ConfirmarAsync(segundo.Id, new ConfirmarCobroRequest
        {
            Detalles = [new CobroDetalleRequest { MetodoPagoId = e.EfectivoId, MonedaId = e.MonedaId, Monto = 60m }]
        });

        Assert.Equal(EstadoVenta.Pagada, (await Ventas.ObtenerAsync(venta.Id)).Estado);
    }

    // ---------- Anulación con cobros ----------

    private async Task<(VentaResponse Venta, int CobroId)> VentaConCobroConfirmadoAsync(EscenarioClinica e)
    {
        var venta = await Ventas.CrearAsync(Solicitud(e)); // 90.00
        await CambiarEstado(venta.Id, EstadoVenta.PendienteCobro, e.CajaId);
        var cobro = await _app.Db.Cobros.AsNoTracking().SingleAsync();
        await _app.Get<ICobroService>().ConfirmarAsync(cobro.Id, new ConfirmarCobroRequest
        {
            Detalles = [new CobroDetalleRequest { MetodoPagoId = e.EfectivoId, MonedaId = e.MonedaId, Monto = 90m }]
        });
        return (venta, cobro.Id);
    }

    [Fact]
    public async Task No_se_anula_una_venta_con_cobros_confirmados()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var (venta, _) = await VentaConCobroConfirmadoAsync(e);

        var porEliminar = await Assert.ThrowsAsync<ConflictException>(() => Ventas.EliminarAsync(venta.Id));
        var porEstado = await Assert.ThrowsAsync<ConflictException>(() => CambiarEstado(venta.Id, EstadoVenta.Anulada));

        Assert.Contains("cobros confirmados", porEliminar.Message);
        Assert.Contains("cobros confirmados", porEstado.Message);
        Assert.Equal(EstadoVenta.Pagada, (await Ventas.ObtenerAsync(venta.Id)).Estado);
    }

    [Fact]
    public async Task Un_cobro_solo_registrado_no_impide_anular_la_venta()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var venta = await Ventas.CrearAsync(Solicitud(e));
        await CambiarEstado(venta.Id, EstadoVenta.PendienteCobro, e.CajaId);

        var anulada = await CambiarEstado(venta.Id, EstadoVenta.Anulada);

        Assert.Equal(EstadoVenta.Anulada, anulada.Estado);
    }

    [Fact]
    public async Task Una_venta_sin_cobros_sigue_pudiendose_anular()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var venta = await Ventas.CrearAsync(Solicitud(e));

        await Ventas.EliminarAsync(venta.Id);

        await Assert.ThrowsAsync<NotFoundException>(() => Ventas.ObtenerAsync(venta.Id));
    }

    [Fact]
    public async Task Con_el_cobro_anulado_la_venta_puede_anularse()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var (venta, cobroId) = await VentaConCobroConfirmadoAsync(e);
        await _app.Get<ICobroService>().AnularAsync(cobroId, new AnularCobroRequest { MotivoAnulacion = "Error de caja" });

        await Ventas.EliminarAsync(venta.Id);

        await Assert.ThrowsAsync<NotFoundException>(() => Ventas.ObtenerAsync(venta.Id));
    }

    // ---------- Listado, métricas y exportación ----------

    private static readonly Clinica.Api.Shared.Pagination.PaginationRequest Pagina = new() { Page = 1, PageSize = 20 };

    [Fact]
    public async Task El_listado_filtra_por_estado_busca_por_numero_y_oculta_las_anuladas()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var a = await Ventas.CrearAsync(Solicitud(e));
        var b = await Ventas.CrearAsync(Solicitud(e));
        await CambiarEstado(b.Id, EstadoVenta.PendienteCobro, e.CajaId);
        var c = await Ventas.CrearAsync(Solicitud(e));
        await Ventas.EliminarAsync(c.Id);

        var todas = await Ventas.ListarAsync(Pagina, null);
        var enCaja = await Ventas.ListarAsync(Pagina, null, EstadoVenta.PendienteCobro);
        var porNumero = await Ventas.ListarAsync(Pagina, a.Numero);

        Assert.Equal(2, todas.TotalItems);
        Assert.True(todas.Items.First().Id > todas.Items.Last().Id);
        Assert.Equal(b.Id, Assert.Single(enCaja.Items).Id);
        Assert.Equal(a.Id, Assert.Single(porNumero.Items).Id);
    }

    [Fact]
    public async Task El_listado_respeta_el_rango_de_fechas()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await Ventas.CrearAsync(Solicitud(e));
        var manana = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));

        Assert.Equal(0, (await Ventas.ListarAsync(Pagina, null, null, manana)).TotalItems);
        Assert.Equal(1, (await Ventas.ListarAsync(Pagina, null, null, null, manana)).TotalItems);
    }

    [Fact]
    public async Task Las_metricas_excluyen_las_ventas_anuladas_del_monto()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await Ventas.CrearAsync(Solicitud(e, cantidad: 1m, precio: 100m, descuento: 0m));
        var enCaja = await Ventas.CrearAsync(Solicitud(e, cantidad: 1m, precio: 50m, descuento: 0m));
        await CambiarEstado(enCaja.Id, EstadoVenta.PendienteCobro, e.CajaId);
        var anulada = await Ventas.CrearAsync(Solicitud(e, cantidad: 1m, precio: 999m, descuento: 0m));
        await CambiarEstado(anulada.Id, EstadoVenta.Anulada);

        var m = await Reportes.ObtenerMetricasAsync();

        Assert.Equal(3, m.TotalVentas);
        Assert.Equal(150m, m.MontoTotal);
        Assert.Equal(150m, m.MontoPorCobrar);
        Assert.Equal(0m, m.MontoCobrado);
        Assert.Equal(75m, m.TicketPromedio);
    }

    [Fact]
    public async Task Las_metricas_sin_ventas_devuelven_ceros()
    {
        await EscenarioClinica.CrearAsync(_app);

        var m = await Reportes.ObtenerMetricasAsync();

        Assert.Equal(0, m.TotalVentas);
        Assert.Equal(0m, m.MontoTotal);
    }

    [Fact]
    public async Task Exportar_a_excel_respeta_el_filtro_de_estado()
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        await Ventas.CrearAsync(Solicitud(e));

        var todas = await Reportes.ExportarExcelAsync(null);
        var pagadas = await Reportes.ExportarExcelAsync(null, EstadoVenta.Pagada);

        Assert.Equal((byte)'P', todas[0]);
        Assert.True(todas.Length > pagadas.Length);
    }

    // ---------- Reglas puras ----------

    [Theory]
    [InlineData(EstadoVenta.Pendiente, EstadoVenta.PendienteCobro, true)]
    [InlineData(EstadoVenta.Pendiente, EstadoVenta.Anulada, true)]
    [InlineData(EstadoVenta.Pendiente, EstadoVenta.Pagada, false)]
    [InlineData(EstadoVenta.PendienteCobro, EstadoVenta.ParcialmentePagada, true)]
    [InlineData(EstadoVenta.PendienteCobro, EstadoVenta.Pagada, true)]
    [InlineData(EstadoVenta.PendienteCobro, EstadoVenta.Pendiente, false)]
    [InlineData(EstadoVenta.ParcialmentePagada, EstadoVenta.Pagada, true)]
    [InlineData(EstadoVenta.ParcialmentePagada, EstadoVenta.PendienteCobro, false)]
    [InlineData(EstadoVenta.Pagada, EstadoVenta.Anulada, true)]
    [InlineData(EstadoVenta.Pagada, EstadoVenta.PendienteCobro, false)]
    [InlineData(EstadoVenta.Anulada, EstadoVenta.Pendiente, false)]
    [InlineData(EstadoVenta.Anulada, EstadoVenta.Anulada, false)]
    public void Tabla_de_transiciones_de_venta(EstadoVenta origen, EstadoVenta destino, bool esperado)
    {
        Assert.Equal(esperado, VentaTransiciones.EsValida(origen, destino));
    }
}
