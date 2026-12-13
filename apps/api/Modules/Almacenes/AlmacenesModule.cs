using Clinica.Api.Modules.Almacenes.AjusteInventario.Endpoints;
using Clinica.Api.Modules.Almacenes.AjusteInventario.Services;
using Clinica.Api.Modules.Almacenes.Almacen.Endpoints;
using Clinica.Api.Modules.Almacenes.Almacen.Services;
using Clinica.Api.Modules.Almacenes.BajaInventario.Endpoints;
using Clinica.Api.Modules.Almacenes.BajaInventario.Services;
using Clinica.Api.Modules.Almacenes.CategoriaProducto.Endpoints;
using Clinica.Api.Modules.Almacenes.CategoriaProducto.Services;
using Clinica.Api.Modules.Almacenes.ConsumoInterno.Endpoints;
using Clinica.Api.Modules.Almacenes.ConsumoInterno.Services;
using Clinica.Api.Modules.Almacenes.Existencia.Endpoints;
using Clinica.Api.Modules.Almacenes.Existencia.Services;
using Clinica.Api.Modules.Almacenes.ExistenciaPartida.Endpoints;
using Clinica.Api.Modules.Almacenes.ExistenciaPartida.Services;
using Clinica.Api.Modules.Almacenes.InventarioFisico.Endpoints;
using Clinica.Api.Modules.Almacenes.InventarioFisico.Services;
using Clinica.Api.Modules.Almacenes.Marca.Endpoints;
using Clinica.Api.Modules.Almacenes.Marca.Services;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Endpoints;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.Almacenes.PartidaInventario.Endpoints;
using Clinica.Api.Modules.Almacenes.PartidaInventario.Services;
using Clinica.Api.Modules.Almacenes.Producto.Endpoints;
using Clinica.Api.Modules.Almacenes.Producto.Services;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Endpoints;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Services;
using Clinica.Api.Modules.Almacenes.AlertasStock.Endpoints;
using Clinica.Api.Modules.Almacenes.AlertasStock.Services;
using Clinica.Api.Modules.Almacenes.Kardex.Endpoints;
using Clinica.Api.Modules.Almacenes.Kardex.Services;
using Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Endpoints;
using Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Services;

namespace Clinica.Api.Modules.Almacenes;

public static class AlmacenesModule
{
    public static IServiceCollection AddAlmacenesModule(
        this IServiceCollection services)
    {
        services.AddScoped<IAlmacenService, AlmacenService>();
        services.AddScoped<ICategoriaProductoService, CategoriaProductoService>();
        services.AddScoped<IMarcaService, MarcaService>();
        services.AddScoped<IProductoService, ProductoService>();
        services.AddScoped<ProductoConsulta>();
        services.AddScoped<ProductoReporteService>();
        services.AddScoped<ProductoEliminacion>();
        services.AddScoped<IProductoImportacionService, ProductoImportacionService>();
        services.AddScoped<IPartidaInventarioService, PartidaInventarioService>();
        services.AddScoped<IExistenciaService, ExistenciaService>();
        services.AddScoped<IExistenciaMovimientoService, ExistenciaMovimientoService>();
        services.AddScoped<IExistenciaPartidaService, ExistenciaPartidaService>();
        services.AddScoped<ITipoMovimientoInventarioService, TipoMovimientoInventarioService>();
        services.AddScoped<IMovimientoInventarioService, MovimientoInventarioService>();
        services.AddScoped<MovimientoInventarioConsulta>();
        services.AddScoped<MovimientoInventarioValidacion>();
        services.AddScoped<MovimientoInventarioReversion>();
        services.AddScoped<ITransferenciaAlmacenService, TransferenciaAlmacenService>();
        services.AddScoped<TransferenciaAlmacenConsulta>();
        services.AddScoped<TransferenciaAlmacenValidacion>();
        services.AddScoped<IInventarioFisicoService, InventarioFisicoService>();
        services.AddScoped<InventarioFisicoConsulta>();
        services.AddScoped<InventarioFisicoAjuste>();
        services.AddScoped<IAjusteInventarioService, AjusteInventarioService>();
        services.AddScoped<IConsumoInternoService, ConsumoInternoService>();
        services.AddScoped<IBajaInventarioService, BajaInventarioService>();
        services.AddScoped<IKardexService, KardexService>();
        services.AddScoped<IAlertasStockService, AlertasStockService>();

        return services;
    }

    public static IEndpointRouteBuilder MapAlmacenesModule(
        this IEndpointRouteBuilder app)
    {
        app.MapAlmacenEndpoints();
        app.MapCategoriaProductoEndpoints();
        app.MapMarcaEndpoints();
        app.MapProductoEndpoints();
        app.MapPartidaInventarioEndpoints();
        app.MapExistenciaEndpoints();
        app.MapExistenciaPartidaEndpoints();
        app.MapTipoMovimientoInventarioEndpoints();
        app.MapMovimientoInventarioEndpoints();
        app.MapTransferenciaAlmacenEndpoints();
        app.MapInventarioFisicoEndpoints();
        app.MapAjusteInventarioEndpoints();
        app.MapConsumoInternoEndpoints();
        app.MapBajaInventarioEndpoints();
        app.MapKardexEndpoints();
        app.MapAlertasStockEndpoints();

        return app;
    }
}
