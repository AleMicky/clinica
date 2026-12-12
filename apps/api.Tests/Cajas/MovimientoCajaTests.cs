using Clinica.Api.Modules.Cajas.MovimientoCaja.Dtos;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Services;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Cajas;

public sealed class MovimientoCajaTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private IMovimientoCajaService Movimientos => _app.Get<IMovimientoCajaService>();
    private IMovimientoCajaReporteService Reportes => _app.Get<IMovimientoCajaReporteService>();
    private IMovimientoCajaCatalogoService Catalogo => _app.Get<IMovimientoCajaCatalogoService>();

    private async Task<(EscenarioClinica Escenario, TipoMovimientoCajaInfo Ingreso, TipoMovimientoCajaInfo Egreso,
        ConceptoMovimientoCajaInfo ConceptoIngreso, ConceptoMovimientoCajaInfo ConceptoEgreso)> PrepararAsync()
    {
        var e = await EscenarioClinica.CrearAsync(_app, montoInicial: 100m);
        var tipos = await Catalogo.ListarTiposAsync();
        var ingreso = tipos.First(t => t.Naturaleza == "ENTRADA");
        var egreso = tipos.First(t => t.Naturaleza == "SALIDA");

        var conceptoIngreso = await Catalogo.CrearConceptoAsync(new CreateConceptoMovimientoCajaRequest
        {
            TipoMovimientoCajaId = ingreso.Id, Codigo = "aporte", Nombre = "Aporte"
        });
        var conceptoEgreso = await Catalogo.CrearConceptoAsync(new CreateConceptoMovimientoCajaRequest
        {
            TipoMovimientoCajaId = egreso.Id, Codigo = "gasto", Nombre = "Gasto menor"
        });

        return (e, ingreso, egreso, conceptoIngreso, conceptoEgreso);
    }

    private static RegistrarMovimientoCajaRequest Registro(
        EscenarioClinica e, TipoMovimientoCajaInfo tipo, ConceptoMovimientoCajaInfo concepto, decimal monto) => new()
    {
        TurnoCajaId = e.TurnoId!.Value,
        TipoMovimientoCajaId = tipo.Id,
        ConceptoMovimientoCajaId = concepto.Id,
        MonedaId = e.MonedaId,
        Monto = monto
    };

    // ---------- Registro de movimientos ----------

    [Fact]
    public async Task Registrar_toma_la_naturaleza_del_tipo_y_calcula_el_monto_en_moneda_base()
    {
        var (e, ingreso, _, concepto, _) = await PrepararAsync();

        var mov = await Movimientos.RegistrarAsync(Registro(e, ingreso, concepto, 25.555m) with { Referencia = "  REC-1  " });

        Assert.Equal("ENTRADA", mov.NaturalezaAplicada);
        Assert.Equal(25.56m, mov.Monto);
        Assert.Equal(25.56m, mov.MontoMonedaBase);
        Assert.Equal("REC-1", mov.Referencia);
    }

    [Fact]
    public async Task El_concepto_debe_pertenecer_al_tipo()
    {
        var (e, ingreso, _, _, conceptoEgreso) = await PrepararAsync();

        await Assert.ThrowsAsync<ConflictException>(() =>
            Movimientos.RegistrarAsync(Registro(e, ingreso, conceptoEgreso, 10m)));
    }

    [Fact]
    public async Task No_se_registra_en_un_turno_cerrado()
    {
        var (e, ingreso, _, concepto, _) = await PrepararAsync();
        var turno = await _app.Db.TurnosCaja.SingleAsync(t => t.Id == e.TurnoId);
        turno.Estado = EstadoTurnoCaja.Cerrado;
        await _app.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<ConflictException>(() =>
            Movimientos.RegistrarAsync(Registro(e, ingreso, concepto, 10m)));
    }

    [Fact]
    public async Task Un_cajero_solo_registra_en_su_propio_turno()
    {
        var (e, ingreso, _, concepto, _) = await PrepararAsync();
        _app.User.IsAdministradorCaja = false;
        _app.User.UserId = 9999; // usuario sin empleado

        await Assert.ThrowsAsync<ConflictException>(() =>
            Movimientos.RegistrarAsync(Registro(e, ingreso, concepto, 10m)));

        _app.User.UserId = (await _app.Db.Users.SingleAsync(u => u.UserName == "ana")).Id;
        var mov = await Movimientos.RegistrarAsync(Registro(e, ingreso, concepto, 10m));
        Assert.Equal(10m, mov.Monto);
    }

    [Fact]
    public async Task Una_moneda_no_base_exige_un_tipo_de_cambio_valido()
    {
        var (e, ingreso, _, concepto, _) = await PrepararAsync();
        var extranjera = new Clinica.Api.Modules.Parametros.Moneda.Entity.Moneda
        {
            Codigo = "USD", Nombre = "Dólar", Simbolo = "$", EsBase = false
        };
        _app.Db.Monedas.Add(extranjera);
        await _app.Db.SaveChangesAsync();

        await Assert.ThrowsAnyAsync<Exception>(() => Movimientos.RegistrarAsync(
            Registro(e, ingreso, concepto, 10m) with { MonedaId = extranjera.Id, TipoCambio = 0m }));

        var mov = await Movimientos.RegistrarAsync(
            Registro(e, ingreso, concepto, 10m) with { MonedaId = extranjera.Id, TipoCambio = 6.96m });
        Assert.Equal(69.6m, mov.MontoMonedaBase);
    }

    // ---------- Anulación ----------

    [Fact]
    public async Task Anular_un_movimiento_lo_oculta_del_listado()
    {
        var (e, ingreso, _, concepto, _) = await PrepararAsync();
        var mov = await Movimientos.RegistrarAsync(Registro(e, ingreso, concepto, 10m));

        await Movimientos.EliminarAsync(mov.Id);

        await Assert.ThrowsAsync<NotFoundException>(() => Movimientos.ObtenerAsync(mov.Id));
    }

    [Fact]
    public async Task No_se_anula_en_un_turno_cerrado()
    {
        var (e, ingreso, _, concepto, _) = await PrepararAsync();
        var mov = await Movimientos.RegistrarAsync(Registro(e, ingreso, concepto, 10m));
        var turno = await _app.Db.TurnosCaja.SingleAsync(t => t.Id == e.TurnoId);
        turno.Estado = EstadoTurnoCaja.Cerrado;
        await _app.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<ConflictException>(() => Movimientos.EliminarAsync(mov.Id));
    }

    // ---------- Listado y métricas ----------

    [Fact]
    public async Task Las_metricas_separan_ingresos_y_egresos()
    {
        var (e, ingreso, egreso, cIng, cEgr) = await PrepararAsync();
        await Movimientos.RegistrarAsync(Registro(e, ingreso, cIng, 80m));
        await Movimientos.RegistrarAsync(Registro(e, ingreso, cIng, 20m));
        await Movimientos.RegistrarAsync(Registro(e, egreso, cEgr, 30m));

        var metricas = await Reportes.ObtenerMetricasAsync();

        Assert.Equal(3, metricas.TotalMovimientos);
        Assert.Equal(100m, metricas.TotalIngresos);
        Assert.Equal(30m, metricas.TotalEgresos);
        Assert.Equal(70m, metricas.BalanceNeto);
        Assert.Equal(2, metricas.CantidadIngresos);
    }

    [Fact]
    public async Task El_listado_filtra_por_turno_y_pagina()
    {
        var (e, ingreso, _, concepto, _) = await PrepararAsync();
        for (var i = 0; i < 3; i++)
            await Movimientos.RegistrarAsync(Registro(e, ingreso, concepto, 10m + i));

        var pagina = await Movimientos.ListarAsync(new PaginationRequest { Page = 1, PageSize = 2 }, null, e.TurnoId);
        var otroTurno = await Movimientos.ListarAsync(new PaginationRequest { Page = 1, PageSize = 2 }, null, 9999);

        Assert.Equal(3, pagina.TotalItems);
        Assert.Equal(2, pagina.Items.Count);
        Assert.Equal(0, otroTurno.TotalItems);
    }

    [Fact]
    public async Task Exportar_a_excel_devuelve_un_archivo()
    {
        var (e, ingreso, _, concepto, _) = await PrepararAsync();
        await Movimientos.RegistrarAsync(Registro(e, ingreso, concepto, 10m));

        var bytes = await Reportes.ExportarExcelAsync(null);

        Assert.True(bytes.Length > 100);
        Assert.Equal((byte)'P', bytes[0]); // .xlsx es un zip: "PK"
    }

    // ---------- Catálogo: tipos ----------

    [Fact]
    public async Task Crear_un_tipo_normaliza_codigo_y_naturaleza()
    {
        await MaestrosData.SembrarAsync(_app);

        var tipo = await Catalogo.CrearTipoAsync(new CreateTipoMovimientoCajaRequest
        {
            Codigo = " ajs ", Nombre = " Ajuste ", Naturaleza = "entrada", Descripcion = "  "
        });

        Assert.Equal("AJS", tipo.Codigo);
        Assert.Equal("Ajuste", tipo.Nombre);
        Assert.Equal("ENTRADA", tipo.Naturaleza);
        Assert.Null(tipo.Descripcion);
    }

    [Fact]
    public async Task No_se_repite_el_codigo_de_un_tipo()
    {
        await MaestrosData.SembrarAsync(_app);
        var existente = (await Catalogo.ListarTiposAsync()).First();

        await Assert.ThrowsAsync<ConflictException>(() => Catalogo.CrearTipoAsync(new CreateTipoMovimientoCajaRequest
        {
            Codigo = existente.Codigo.ToLowerInvariant(), Nombre = "Otro", Naturaleza = "ENTRADA"
        }));
    }

    [Fact]
    public async Task Listar_tipos_filtra_por_naturaleza()
    {
        await MaestrosData.SembrarAsync(_app);

        var salidas = await Catalogo.ListarTiposAsync("salida");

        Assert.NotEmpty(salidas);
        Assert.All(salidas, t => Assert.Equal("SALIDA", t.Naturaleza));
    }

    [Fact]
    public async Task Actualizar_un_tipo_no_puede_usar_el_codigo_de_otro()
    {
        await MaestrosData.SembrarAsync(_app);
        var tipos = (await Catalogo.ListarTiposAsync()).ToList();
        var a = tipos[0];
        var b = tipos[1];

        await Assert.ThrowsAsync<ConflictException>(() => Catalogo.ActualizarTipoAsync(a.Id,
            new UpdateTipoMovimientoCajaRequest { Codigo = b.Codigo, Nombre = a.Nombre, Naturaleza = a.Naturaleza }));

        var ok = await Catalogo.ActualizarTipoAsync(a.Id,
            new UpdateTipoMovimientoCajaRequest { Codigo = a.Codigo, Nombre = "Renombrado", Naturaleza = a.Naturaleza });
        Assert.Equal("Renombrado", ok.Nombre);
    }

    [Fact]
    public async Task No_se_elimina_un_tipo_con_conceptos_o_movimientos()
    {
        var (e, ingreso, egreso, concepto, _) = await PrepararAsync();

        var porConceptos = await Assert.ThrowsAsync<ConflictException>(() => Catalogo.EliminarTipoAsync(ingreso.Id));
        Assert.Contains("conceptos", porConceptos.Message);

        await Movimientos.RegistrarAsync(Registro(e, ingreso, concepto, 10m));
        foreach (var c in await Catalogo.ListarConceptosAsync(egreso.Id))
            await Catalogo.EliminarConceptoAsync(c.Id);
        await Catalogo.EliminarTipoAsync(egreso.Id);

        Assert.DoesNotContain(await Catalogo.ListarTiposAsync(), t => t.Id == egreso.Id);
        await Assert.ThrowsAsync<NotFoundException>(() => Catalogo.ObtenerTipoAsync(egreso.Id));
    }

    // ---------- Catálogo: conceptos ----------

    [Fact]
    public async Task Un_concepto_necesita_un_tipo_existente_y_codigo_unico_dentro_del_tipo()
    {
        await MaestrosData.SembrarAsync(_app);
        var tipo = (await Catalogo.ListarTiposAsync()).First();

        await Assert.ThrowsAsync<NotFoundException>(() => Catalogo.CrearConceptoAsync(
            new CreateConceptoMovimientoCajaRequest { TipoMovimientoCajaId = 9999, Codigo = "x", Nombre = "X" }));

        var creado = await Catalogo.CrearConceptoAsync(
            new CreateConceptoMovimientoCajaRequest { TipoMovimientoCajaId = tipo.Id, Codigo = "x", Nombre = "X" });
        Assert.Equal("X", creado.Codigo);

        await Assert.ThrowsAsync<ConflictException>(() => Catalogo.CrearConceptoAsync(
            new CreateConceptoMovimientoCajaRequest { TipoMovimientoCajaId = tipo.Id, Codigo = "X", Nombre = "Otro" }));
    }

    [Fact]
    public async Task Listar_conceptos_filtra_por_tipo_y_actualizar_valida_duplicados()
    {
        var (_, ingreso, egreso, cIng, _) = await PrepararAsync();

        var delIngreso = await Catalogo.ListarConceptosAsync(ingreso.Id);
        Assert.Contains(delIngreso, c => c.Id == cIng.Id);
        Assert.All(delIngreso, c => Assert.Equal(ingreso.Id, c.TipoMovimientoCajaId));
        Assert.True((await Catalogo.ListarConceptosAsync()).Count > delIngreso.Count);

        var otro = await Catalogo.CrearConceptoAsync(new CreateConceptoMovimientoCajaRequest
        {
            TipoMovimientoCajaId = ingreso.Id, Codigo = "otro", Nombre = "Otro"
        });
        await Assert.ThrowsAsync<ConflictException>(() => Catalogo.ActualizarConceptoAsync(otro.Id,
            new UpdateConceptoMovimientoCajaRequest { TipoMovimientoCajaId = ingreso.Id, Codigo = cIng.Codigo, Nombre = "Otro" }));

        var movido = await Catalogo.ActualizarConceptoAsync(otro.Id,
            new UpdateConceptoMovimientoCajaRequest { TipoMovimientoCajaId = egreso.Id, Codigo = "otro", Nombre = "Otro" });
        Assert.Equal(egreso.Id, movido.TipoMovimientoCajaId);
    }

    [Fact]
    public async Task No_se_elimina_un_concepto_con_movimientos()
    {
        var (e, ingreso, _, concepto, _) = await PrepararAsync();
        await Movimientos.RegistrarAsync(Registro(e, ingreso, concepto, 10m));

        await Assert.ThrowsAsync<ConflictException>(() => Catalogo.EliminarConceptoAsync(concepto.Id));
    }
}
