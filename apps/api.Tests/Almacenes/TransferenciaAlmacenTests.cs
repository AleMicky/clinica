using Clinica.Api.Modules.Almacenes.Almacen.Entity;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Entity;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Enums;
using Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Dtos;
using Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Enums;
using Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Services;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.Almacenes;

/// <summary>
/// Fijan el comportamiento actual de las transferencias entre almacenes (flujo de estados y
/// movimientos de inventario) para poder reorganizar el servicio sin cambiar sus reglas.
/// </summary>
public sealed class TransferenciaAlmacenTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private ITransferenciaAlmacenService Service => _app.Get<ITransferenciaAlmacenService>();

    /// <summary>Origen con 10 unidades, un destino vacío y los tipos de transferencia configurados.</summary>
    private async Task<(InventarioData Data, int DestinoId)> EscenarioAsync()
    {
        var data = await InventarioData.CrearAsync(_app.Db);
        var destino = new Almacen { Codigo = "ALM-02", Nombre = "Almacén sucursal" };
        _app.Db.AddRange(destino,
            new TipoMovimientoInventario
            {
                Codigo = "TRANSFERENCIA_SALIDA", Nombre = "Salida por transferencia",
                Naturaleza = NaturalezaMovimiento.Salida
            },
            new TipoMovimientoInventario
            {
                Codigo = "TRANSFERENCIA_ENTRADA", Nombre = "Entrada por transferencia",
                Naturaleza = NaturalezaMovimiento.Entrada
            });
        await _app.Db.SaveChangesAsync();

        var movimientos = _app.Get<IMovimientoInventarioService>();
        var entrada = await movimientos.CrearAsync(new CreateMovimientoInventarioRequest
        {
            TipoMovimientoInventarioId = data.TipoEntradaId,
            AlmacenId = data.AlmacenId,
            FechaMovimiento = DateTime.UtcNow,
            Detalles = [new MovimientoInventarioDetalleRequest
                { ProductoId = data.ProductoId, Cantidad = 10, CostoUnitario = 5m }]
        });
        await movimientos.ConfirmarAsync(entrada.Id);
        return (data, destino.Id);
    }

    private static CreateTransferenciaAlmacenRequest Request(InventarioData data, int destinoId,
        decimal cantidad = 4) => new()
    {
        AlmacenOrigenId = data.AlmacenId,
        AlmacenDestinoId = destinoId,
        FechaSolicitud = DateTime.UtcNow,
        Observacion = "  Reposición ",
        Detalles = [new TransferenciaAlmacenDetalleRequest { ProductoId = data.ProductoId, CantidadSolicitada = cantidad }]
    };

    private static TransferenciaDetalleCantidadRequest[] Cantidad(TransferenciaAlmacenResponse t, decimal c) =>
        [new TransferenciaDetalleCantidadRequest { DetalleId = t.Detalles.Single().Id, Cantidad = c }];

    private async Task<decimal> StockAsync(int almacenId) =>
        await _app.Db.Existencias.Where(x => x.AlmacenId == almacenId).Select(x => x.Cantidad).SingleOrDefaultAsync();

    private async Task<TransferenciaAlmacenResponse> AprobadaAsync(InventarioData data, int destinoId,
        decimal solicitada = 4, decimal aprobada = 4)
    {
        var t = await Service.CrearAsync(Request(data, destinoId, solicitada));
        await Service.SolicitarAsync(t.Id);
        return await Service.AprobarAsync(t.Id,
            new AprobarTransferenciaAlmacenRequest { Cantidades = Cantidad(t, aprobada) });
    }

    [Fact]
    public async Task Crear_deja_la_transferencia_en_borrador_con_numero_y_observacion_limpia()
    {
        var (data, destino) = await EscenarioAsync();

        var t = await Service.CrearAsync(Request(data, destino));

        Assert.Equal(EstadoTransferenciaAlmacen.Borrador, t.Estado);
        Assert.False(string.IsNullOrWhiteSpace(t.Numero));
        Assert.Equal("Reposición", t.Observacion);
        Assert.Equal("Almacén central", t.AlmacenOrigenNombre);
        Assert.Equal("Almacén sucursal", t.AlmacenDestinoNombre);
        Assert.Equal(4m, t.Detalles.Single().CantidadSolicitada);
        Assert.Equal(10m, await StockAsync(data.AlmacenId));
    }

    [Fact]
    public async Task Crear_rechaza_datos_invalidos()
    {
        var (data, destino) = await EscenarioAsync();

        await Assert.ThrowsAsync<BusinessException>(() =>
            Service.CrearAsync(Request(data, destino) with { Detalles = [] }));
        await Assert.ThrowsAsync<BusinessException>(() =>
            Service.CrearAsync(Request(data, data.AlmacenId)));
        await Assert.ThrowsAsync<BusinessException>(() =>
            Service.CrearAsync(Request(data, destino, cantidad: 0)));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            Service.CrearAsync(Request(data, 999)));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            Service.CrearAsync(Request(data with { ProductoId = 999 }, destino)));
    }

    [Fact]
    public async Task Actualizar_reemplaza_los_detalles_solo_en_borrador()
    {
        var (data, destino) = await EscenarioAsync();
        var t = await Service.CrearAsync(Request(data, destino));

        var actualizada = await Service.ActualizarAsync(t.Id, new UpdateTransferenciaAlmacenRequest
        {
            AlmacenOrigenId = data.AlmacenId, AlmacenDestinoId = destino, FechaSolicitud = DateTime.UtcNow,
            Detalles = [new TransferenciaAlmacenDetalleRequest { ProductoId = data.ProductoId, CantidadSolicitada = 7 }]
        });

        Assert.Equal(7m, actualizada.Detalles.Single().CantidadSolicitada);
        Assert.Null(actualizada.Observacion);

        await Service.SolicitarAsync(t.Id);
        await Assert.ThrowsAsync<ConflictException>(() => Service.ActualizarAsync(t.Id,
            new UpdateTransferenciaAlmacenRequest
            {
                AlmacenOrigenId = data.AlmacenId, AlmacenDestinoId = destino, FechaSolicitud = DateTime.UtcNow,
                Detalles = Request(data, destino).Detalles
            }));
    }

    [Fact]
    public async Task Eliminar_solo_borradores_y_los_oculta_del_listado()
    {
        var (data, destino) = await EscenarioAsync();
        var borrador = await Service.CrearAsync(Request(data, destino));
        var solicitada = await Service.CrearAsync(Request(data, destino));
        await Service.SolicitarAsync(solicitada.Id);

        await Service.EliminarAsync(borrador.Id);

        await Assert.ThrowsAsync<NotFoundException>(() => Service.ObtenerAsync(borrador.Id));
        await Assert.ThrowsAsync<ConflictException>(() => Service.EliminarAsync(solicitada.Id));
    }

    [Fact]
    public async Task El_flujo_completo_mueve_el_stock_del_origen_al_destino()
    {
        var (data, destino) = await EscenarioAsync();
        var aprobada = await AprobadaAsync(data, destino);
        Assert.Equal(EstadoTransferenciaAlmacen.Aprobada, aprobada.Estado);
        Assert.Equal(4m, aprobada.Detalles.Single().CantidadAprobada);
        Assert.Equal(1, aprobada.SolicitadoPorId);
        Assert.Equal(1, aprobada.AprobadoPorId);

        var despachada = await Service.DespacharAsync(aprobada.Id,
            new DespacharTransferenciaAlmacenRequest { Cantidades = Cantidad(aprobada, 4) });

        Assert.Equal(EstadoTransferenciaAlmacen.Despachada, despachada.Estado);
        Assert.NotNull(despachada.FechaDespacho);
        Assert.Equal(6m, await StockAsync(data.AlmacenId));
        Assert.Equal(0m, await StockAsync(destino));

        var recibida = await Service.RecibirAsync(aprobada.Id,
            new RecibirTransferenciaAlmacenRequest { Cantidades = Cantidad(aprobada, 4) });

        Assert.Equal(EstadoTransferenciaAlmacen.Recibida, recibida.Estado);
        Assert.NotNull(recibida.FechaRecepcion);
        Assert.Equal(4m, recibida.Detalles.Single().CantidadRecibida);
        Assert.Equal(6m, await StockAsync(data.AlmacenId));
        Assert.Equal(4m, await StockAsync(destino));
    }

    [Fact]
    public async Task Despachar_y_recibir_generan_movimientos_integrados_referenciados()
    {
        var (data, destino) = await EscenarioAsync();
        var t = await AprobadaAsync(data, destino);
        await Service.DespacharAsync(t.Id, new DespacharTransferenciaAlmacenRequest { Cantidades = Cantidad(t, 4) });
        await Service.RecibirAsync(t.Id, new RecibirTransferenciaAlmacenRequest { Cantidades = Cantidad(t, 4) });

        var movimientos = await _app.Db.MovimientosInventario
            .Where(x => x.ReferenciaTipo == "TRANSFERENCIA_ALMACEN")
            .OrderBy(x => x.Id).ToListAsync();

        Assert.Equal(2, movimientos.Count);
        Assert.All(movimientos, m => Assert.Equal(t.Id, m.ReferenciaId));
        Assert.All(movimientos, m => Assert.True(m.EsIntegrado));
        Assert.Equal(data.AlmacenId, movimientos[0].AlmacenId);
        Assert.Equal(destino, movimientos[1].AlmacenId);
    }

    [Fact]
    public async Task Las_transiciones_exigen_el_estado_anterior()
    {
        var (data, destino) = await EscenarioAsync();
        var t = await Service.CrearAsync(Request(data, destino));
        var vacio = Cantidad(t, 1);

        await Assert.ThrowsAsync<ConflictException>(() =>
            Service.AprobarAsync(t.Id, new AprobarTransferenciaAlmacenRequest { Cantidades = vacio }));
        await Assert.ThrowsAsync<ConflictException>(() =>
            Service.DespacharAsync(t.Id, new DespacharTransferenciaAlmacenRequest { Cantidades = vacio }));
        await Assert.ThrowsAsync<ConflictException>(() =>
            Service.RecibirAsync(t.Id, new RecibirTransferenciaAlmacenRequest { Cantidades = vacio }));

        await Service.SolicitarAsync(t.Id);
        await Assert.ThrowsAsync<ConflictException>(() => Service.SolicitarAsync(t.Id));
    }

    [Fact]
    public async Task Las_cantidades_de_una_transicion_se_validan()
    {
        var (data, destino) = await EscenarioAsync();
        var t = await Service.CrearAsync(Request(data, destino));
        await Service.SolicitarAsync(t.Id);

        await Assert.ThrowsAsync<BusinessException>(() => Service.AprobarAsync(t.Id,
            new AprobarTransferenciaAlmacenRequest { Cantidades = Cantidad(t, -1) }));
        await Assert.ThrowsAsync<NotFoundException>(() => Service.AprobarAsync(t.Id,
            new AprobarTransferenciaAlmacenRequest
            {
                Cantidades = [new TransferenciaDetalleCantidadRequest { DetalleId = 999, Cantidad = 1 }]
            }));
    }

    [Fact]
    public async Task Despachar_mas_de_lo_que_hay_falla_y_no_descuenta_stock()
    {
        var (data, destino) = await EscenarioAsync();
        var t = await AprobadaAsync(data, destino, solicitada: 50, aprobada: 50);

        await Assert.ThrowsAnyAsync<Exception>(() => Service.DespacharAsync(t.Id,
            new DespacharTransferenciaAlmacenRequest { Cantidades = Cantidad(t, 50) }));

        // EF InMemory no revierte transacciones: solo se comprueba que el stock no se descuenta.
        Assert.Equal(10m, await StockAsync(data.AlmacenId));
    }

    [Fact]
    public async Task Cancelar_guarda_el_motivo_y_no_se_puede_tras_recibir_o_cancelar()
    {
        var (data, destino) = await EscenarioAsync();
        var t = await Service.CrearAsync(Request(data, destino));

        var cancelada = await Service.CancelarAsync(t.Id,
            new CancelarTransferenciaAlmacenRequest { MotivoCancelacion = " Ya no hace falta " });

        Assert.Equal(EstadoTransferenciaAlmacen.Cancelada, cancelada.Estado);
        Assert.Equal("Ya no hace falta", cancelada.Observacion);
        await Assert.ThrowsAsync<ConflictException>(() => Service.CancelarAsync(t.Id,
            new CancelarTransferenciaAlmacenRequest { MotivoCancelacion = "otra vez" }));

        var recibida = await AprobadaAsync(data, destino);
        await Service.DespacharAsync(recibida.Id,
            new DespacharTransferenciaAlmacenRequest { Cantidades = Cantidad(recibida, 4) });
        await Service.RecibirAsync(recibida.Id,
            new RecibirTransferenciaAlmacenRequest { Cantidades = Cantidad(recibida, 4) });
        await Assert.ThrowsAsync<ConflictException>(() => Service.CancelarAsync(recibida.Id,
            new CancelarTransferenciaAlmacenRequest { MotivoCancelacion = "tarde" }));
    }

    [Fact]
    public async Task Listar_filtra_por_almacen_y_estado()
    {
        var (data, destino) = await EscenarioAsync();
        var a = await Service.CrearAsync(Request(data, destino));
        await Service.CrearAsync(Request(data, destino));
        await Service.SolicitarAsync(a.Id);

        var solicitadas = await Service.ListarAsync(data.AlmacenId, destino, EstadoTransferenciaAlmacen.Solicitada,
            null, new PaginationRequest());
        var inverso = await Service.ListarAsync(destino, data.AlmacenId, null, null, new PaginationRequest());

        Assert.Single(solicitadas.Items);
        Assert.Empty(inverso.Items);
    }
}
