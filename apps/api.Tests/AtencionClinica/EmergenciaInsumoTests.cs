using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Services;
using Clinica.Api.Modules.Farmacia.Dispensacion.Enums;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Tests.AtencionClinica;

public sealed class EmergenciaInsumoTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private IEmergenciaInsumoService Insumos => _app.Get<IEmergenciaInsumoService>();

    /// <summary>Emergencia en curso (con o sin admisión) y un almacén con 10 unidades a 10 Bs cada una.</summary>
    private async Task<(int EmergenciaId, InventarioData Data)> EscenarioAsync(
        bool conAdmision, decimal precioVenta = 10m)
    {
        var e = await EscenarioClinica.CrearAsync(_app);
        var data = await InventarioData.CrearAsync(_app.Db);

        var producto = await _app.Db.Productos.SingleAsync(x => x.Id == data.ProductoId);
        producto.PrecioVenta = precioVenta;
        await _app.Db.SaveChangesAsync();

        var movimientos = _app.Get<IMovimientoInventarioService>();
        var entrada = await movimientos.CrearAsync(new CreateMovimientoInventarioRequest
        {
            TipoMovimientoInventarioId = data.TipoEntradaId,
            AlmacenId = data.AlmacenId,
            FechaMovimiento = DateTime.UtcNow,
            Detalles = [new MovimientoInventarioDetalleRequest { ProductoId = data.ProductoId, Cantidad = 10, CostoUnitario = 5m }]
        });
        await movimientos.ConfirmarAsync(entrada.Id);

        var emergencia = await _app.Get<IEmergenciaService>().RegistrarAsync(new RegistrarEmergenciaRequest
        {
            PacienteId = e.PacienteId,
            AdmisionId = conAdmision ? e.AdmisionId : null,
            MotivoConsulta = "Dolor torácico"
        });
        return (emergencia.Id, data);
    }

    private async Task<(decimal Cantidad, decimal Reservada)> StockAsync()
    {
        _app.Db.ChangeTracker.Clear();
        var existencia = await _app.Db.Existencias.SingleAsync();
        return (existencia.Cantidad, existencia.CantidadReservada);
    }

    private static RegistrarEmergenciaInsumoRequest Pedido(InventarioData d, decimal cantidad) =>
        new() { AlmacenId = d.AlmacenId, ProductoId = d.ProductoId, Cantidad = cantidad };

    [Fact]
    public async Task Con_admision_el_insumo_se_entrega_al_instante_y_descuenta_el_stock()
    {
        var (emergenciaId, data) = await EscenarioAsync(conAdmision: true);

        var insumo = await Insumos.RegistrarAsync(emergenciaId, Pedido(data, 3));

        Assert.Equal(EstadoEmergenciaInsumo.Registrado, insumo.Estado);
        Assert.Equal(EstadoDispensacion.Entregado, insumo.DispensacionEstado);
        Assert.Equal(30m, insumo.Total);
        Assert.NotNull(insumo.DispensacionNumero);
        Assert.Equal((7m, 0m), await StockAsync());
        Assert.Single(await Insumos.ListarAsync(emergenciaId));
    }

    [Fact]
    public async Task Sin_admision_se_crea_la_cuenta_y_el_insumo_se_entrega_al_instante()
    {
        var (emergenciaId, data) = await EscenarioAsync(conAdmision: false);

        var insumo = await Insumos.RegistrarAsync(emergenciaId, Pedido(data, 3));

        Assert.Equal(EstadoDispensacion.Entregado, insumo.DispensacionEstado);
        Assert.Equal((7m, 0m), await StockAsync());
        var emergencia = await _app.Get<IEmergenciaService>().ObtenerAsync(emergenciaId);
        Assert.NotNull(emergencia.AdmisionId);
        var cargos = await _app.Db.AdmisionesDetalles.Where(x => x.AdmisionId == emergencia.AdmisionId && x.Activo).ToListAsync();
        Assert.Equal(30m, cargos.Sum(x => x.Total));
    }

    [Fact]
    public async Task Anular_el_insumo_retira_su_cargo_de_la_cuenta()
    {
        var (emergenciaId, data) = await EscenarioAsync(conAdmision: false);
        var insumo = await Insumos.RegistrarAsync(emergenciaId, Pedido(data, 3));

        await Insumos.AnularAsync(emergenciaId, insumo.Id, new AnularEmergenciaInsumoRequest { MotivoAnulacion = "Error" });

        _app.Db.ChangeTracker.Clear();
        Assert.DoesNotContain(await _app.Db.AdmisionesDetalles.ToListAsync(), x => x.Activo);
        Assert.Equal((10m, 0m), await StockAsync());
    }

    [Fact]
    public async Task Sin_stock_suficiente_no_se_registra_el_insumo()
    {
        var (emergenciaId, data) = await EscenarioAsync(conAdmision: true);

        await Assert.ThrowsAsync<BusinessException>(() => Insumos.RegistrarAsync(emergenciaId, Pedido(data, 50)));

        Assert.Equal((10m, 0m), await StockAsync());
        Assert.Empty(await Insumos.ListarAsync(emergenciaId));
    }

    [Fact]
    public async Task Un_lote_registra_varios_productos_y_se_anulan_por_separado()
    {
        var (emergenciaId, data) = await EscenarioAsync(conAdmision: true);

        var lote = await Insumos.RegistrarLoteAsync(emergenciaId, new RegistrarEmergenciaInsumosLoteRequest
        {
            Insumos = [Pedido(data, 2), Pedido(data, 3)]
        });

        Assert.Equal(2, lote.Count);
        Assert.NotEqual(lote[0].DispensacionId, lote[1].DispensacionId);
        Assert.Equal((5m, 0m), await StockAsync());

        await Insumos.AnularAsync(emergenciaId, lote[0].Id, new AnularEmergenciaInsumoRequest { MotivoAnulacion = "Error" });

        Assert.Equal((7m, 0m), await StockAsync());
        Assert.Equal(EstadoEmergenciaInsumo.Registrado, (await Insumos.ListarAsync(emergenciaId))[1].Estado);
    }

    [Fact]
    public async Task Un_lote_que_supera_el_stock_acumulado_es_rechazado()
    {
        var (emergenciaId, data) = await EscenarioAsync(conAdmision: true);

        // 6 + 6 supera las 10 unidades: la segunda línea falla. El rollback de la primera lo hace la
        // transacción de SQL Server; la base en memoria no soporta transacciones y no lo puede verificar.
        await Assert.ThrowsAsync<BusinessException>(() => Insumos.RegistrarLoteAsync(emergenciaId,
            new RegistrarEmergenciaInsumosLoteRequest { Insumos = [Pedido(data, 6), Pedido(data, 6)] }));
    }

    [Fact]
    public async Task Anular_un_insumo_entregado_restituye_el_stock()
    {
        var (emergenciaId, data) = await EscenarioAsync(conAdmision: true);
        var insumo = await Insumos.RegistrarAsync(emergenciaId, Pedido(data, 4));

        var anulado = await Insumos.AnularAsync(emergenciaId, insumo.Id,
            new AnularEmergenciaInsumoRequest { MotivoAnulacion = "Registrado por error" });

        Assert.Equal(EstadoEmergenciaInsumo.Anulado, anulado.Estado);
        Assert.Equal(EstadoDispensacion.Anulado, anulado.DispensacionEstado);
        Assert.Equal((10m, 0m), await StockAsync());
        await Assert.ThrowsAsync<ConflictException>(() => Insumos.AnularAsync(emergenciaId, insumo.Id,
            new AnularEmergenciaInsumoRequest { MotivoAnulacion = "Otra vez" }));
    }

    [Fact]
    public async Task No_se_registran_insumos_en_una_emergencia_cerrada()
    {
        var (emergenciaId, data) = await EscenarioAsync(conAdmision: true);
        var emergencias = _app.Get<IEmergenciaService>();
        await emergencias.IniciarAtencionAsync(emergenciaId);
        await emergencias.CerrarAsync(emergenciaId,
            new CerrarEmergenciaRequest { Estado = EstadoEmergencia.Alta, Conducta = "Alta médica" });

        await Assert.ThrowsAsync<ConflictException>(() => Insumos.RegistrarAsync(emergenciaId, Pedido(data, 1)));
        Assert.Equal((10m, 0m), await StockAsync());
    }
}
