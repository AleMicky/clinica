using Clinica.Api.Modules.Almacenes.AjusteInventario.Entity;
using Clinica.Api.Modules.Compras.CotizacionCompra.Entity;
using Clinica.Api.Modules.Compras.DevolucionProveedor.Entity;
using Clinica.Api.Modules.Compras.OrdenCompra.Entity;
using Clinica.Api.Modules.Compras.Proveedor.Entity;
using Clinica.Api.Modules.Compras.RecepcionCompra.Entity;
using Clinica.Api.Modules.Compras.SolicitudCompra.Entity;
using Clinica.Api.Modules.Almacenes.Almacen.Entity;
using Clinica.Api.Modules.Almacenes.BajaInventario.Entity;
using Clinica.Api.Modules.Almacenes.CategoriaProducto.Entity;
using Clinica.Api.Modules.Almacenes.ConsumoInterno.Entity;
using Clinica.Api.Modules.Almacenes.Existencia.Entity;
using Clinica.Api.Modules.Almacenes.ExistenciaPartida.Entity;
using Clinica.Api.Modules.Almacenes.InventarioFisico.Entity;
using Clinica.Api.Modules.Almacenes.Marca.Entity;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity;
using Clinica.Api.Modules.Almacenes.PartidaInventario.Entity;
using Clinica.Api.Modules.Almacenes.Producto.Entity;
using Clinica.Api.Modules.Almacenes.ReservaStock.Entity;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Entity;
using Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Entity;
using Clinica.Api.Modules.Farmacia.Dispensacion.Entity;
using Clinica.Api.Modules.Quirofano.Cirugia.Entity;
using Clinica.Api.Modules.Cajas.ArqueoCaja.Entity;
using Clinica.Api.Modules.Cajas.Caja.Entity;
using Clinica.Api.Modules.Cajas.Cobro.Entity;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Entity;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Notificaciones.Entity;
using Clinica.Api.Modules.Parametros.Banco.Entity;
using Clinica.Api.Modules.Parametros.Catalogo.Entity;
using Clinica.Api.Modules.Parametros.Correlativo.Entity;
using Clinica.Api.Modules.Parametros.MetodoPago.Entity;
using Clinica.Api.Modules.Parametros.Moneda.Entity;
using Clinica.Api.Modules.Parametros.UnidadesMedida.Entity;
using Clinica.Api.Modules.Recepcion.Admision.Entity;
using Clinica.Api.Modules.Recepcion.Pacientes.Entity;
using Clinica.Api.Modules.RecursosHumanos.Area.Entity;
using Clinica.Api.Modules.RecursosHumanos.AsignacionEmpleado.Entity;
using Clinica.Api.Modules.RecursosHumanos.Cargo.Entity;
using Clinica.Api.Modules.RecursosHumanos.Empleado.Entity;
using Clinica.Api.Modules.RecursosHumanos.Especialidad.Entity;
using Clinica.Api.Modules.RecursosHumanos.Medico.Entity;
using Clinica.Api.Modules.RecursosHumanos.TipoArea.Entity;
using Clinica.Api.Modules.Seguridad.OpcionMenu.Entity;
using Clinica.Api.Modules.Seguridad.Personas.Entity;
using Clinica.Api.Modules.Seguridad.Roles.Entity;
using Clinica.Api.Modules.Seguridad.Usuarios.Entity;
using Clinica.Api.Modules.Servicios.CategoriaServicio.Entity;
using Clinica.Api.Modules.Servicios.Convenios.Entity;
using Clinica.Api.Modules.Servicios.Servicios.Entity;
using Clinica.Api.Modules.Servicios.Tarifas.Entity;
using Clinica.Api.Modules.Ventas.Venta.Entity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Data;

public class AppDbContext(
    DbContextOptions<AppDbContext> options)
    : IdentityDbContext<Usuario, Rol, int>(options)
{
    public DbSet<AjusteInventario> AjustesInventario => Set<AjusteInventario>();
    public DbSet<AjusteInventarioDetalle> AjustesInventarioDetalles => Set<AjusteInventarioDetalle>();
    public DbSet<Almacen> Almacenes => Set<Almacen>();
    public DbSet<CategoriaProducto> CategoriasProducto => Set<CategoriaProducto>();
    public DbSet<Marca> Marcas => Set<Marca>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<PartidaInventario> PartidasInventario => Set<PartidaInventario>();
    public DbSet<Existencia> Existencias => Set<Existencia>();
    public DbSet<ExistenciaPartida> ExistenciasPartidas => Set<ExistenciaPartida>();
    public DbSet<TipoMovimientoInventario> TiposMovimientoInventario => Set<TipoMovimientoInventario>();
    public DbSet<MovimientoInventario> MovimientosInventario => Set<MovimientoInventario>();
    public DbSet<MovimientoInventarioDetalle> MovimientosInventarioDetalles => Set<MovimientoInventarioDetalle>();
    public DbSet<MovimientoInventarioPartida> MovimientosInventarioPartidas => Set<MovimientoInventarioPartida>();
    public DbSet<TransferenciaAlmacen> TransferenciasAlmacen => Set<TransferenciaAlmacen>();
    public DbSet<TransferenciaAlmacenDetalle> TransferenciasAlmacenDetalles => Set<TransferenciaAlmacenDetalle>();
    public DbSet<InventarioFisico> InventariosFisicos => Set<InventarioFisico>();
    public DbSet<InventarioFisicoDetalle> InventariosFisicosDetalles => Set<InventarioFisicoDetalle>();
    public DbSet<ReservaStock> ReservasStock => Set<ReservaStock>();
    public DbSet<ReservaStockDetalle> ReservasStockDetalles => Set<ReservaStockDetalle>();
    public DbSet<ConsumoInterno> ConsumosInterno => Set<ConsumoInterno>();
    public DbSet<ConsumoInternoDetalle> ConsumosInternoDetalles => Set<ConsumoInternoDetalle>();
    public DbSet<BajaInventario> BajasInventario => Set<BajaInventario>();
    public DbSet<BajaInventarioDetalle> BajasInventarioDetalles => Set<BajaInventarioDetalle>();
    public DbSet<CatalogoGrupo> CatalogosGrupos => Set<CatalogoGrupo>();
    public DbSet<CatalogoItem> CatalogosItems => Set<CatalogoItem>();
    public DbSet<UnidadesMedida> UnidadesMedida => Set<UnidadesMedida>();
    public DbSet<Moneda> Monedas => Set<Moneda>();
    public DbSet<MetodoPago> MetodosPago => Set<MetodoPago>();
    public DbSet<Banco> Bancos => Set<Banco>();
    public DbSet<CuentaBancaria> CuentasBancarias => Set<CuentaBancaria>();
    public DbSet<TipoCambio> TiposCambio => Set<TipoCambio>();
    public DbSet<Persona> Personas => Set<Persona>();
    public DbSet<TipoArea> TiposArea => Set<TipoArea>();
    public DbSet<Area> Areas => Set<Area>();
    public DbSet<Cargo> Cargos => Set<Cargo>();
    public DbSet<Empleado> Empleados => Set<Empleado>();
    public DbSet<AsignacionEmpleado> AsignacionesEmpleado => Set<AsignacionEmpleado>();
    public DbSet<Especialidad> Especialidades => Set<Especialidad>();
    public DbSet<Medico> Medicos => Set<Medico>();
    public DbSet<MedicoEspecialidad> MedicosEspecialidades => Set<MedicoEspecialidad>();
    public DbSet<MedicoServicioAcuerdo> MedicosServiciosAcuerdos => Set<MedicoServicioAcuerdo>();
    public DbSet<Paciente> Pacientes => Set<Paciente>();
    public DbSet<PacienteConvenio> PacientesConvenios => Set<PacienteConvenio>();
    public DbSet<Admision> Admisiones => Set<Admision>();
    public DbSet<AdmisionDetalle> AdmisionesDetalles => Set<AdmisionDetalle>();
    public DbSet<CategoriaServicio> CategoriaServicio => Set<CategoriaServicio>();
    public DbSet<Convenio> Convenios => Set<Convenio>();
    public DbSet<ConvenioTarifario> ConveniosTarifarios => Set<ConvenioTarifario>();
    public DbSet<Servicio> Servicio => Set<Servicio>();
    public DbSet<Tarifario> Tarifarios => Set<Tarifario>();
    public DbSet<TarifarioDetalle> TarifariosDetalles => Set<TarifarioDetalle>();
    public DbSet<Venta> Ventas => Set<Venta>();
    public DbSet<VentaDetalle> VentaDetalles => Set<VentaDetalle>();
    public DbSet<VentaPagador> VentaPagadores => Set<VentaPagador>();
    public DbSet<Correlativo>  Correlativo => Set<Correlativo>();
    public DbSet<Caja> Cajas => Set<Caja>();
    public DbSet<TurnoCaja> TurnosCaja => Set<TurnoCaja>();
    public DbSet<ArqueoCaja> ArqueosCaja => Set<ArqueoCaja>();
    public DbSet<DetalleArqueoCaja> DetalleArqueosCaja => Set<DetalleArqueoCaja>();
    public DbSet<TipoMovimientoCaja> TiposMovimientoCaja => Set<TipoMovimientoCaja>();
    public DbSet<ConceptoMovimientoCaja> ConceptosMovimientoCaja => Set<ConceptoMovimientoCaja>();
    public DbSet<MovimientoCaja> MovimientosCaja => Set<MovimientoCaja>();
    public DbSet<Cobro> Cobros => Set<Cobro>();
    public DbSet<CobroDetalle> CobroDetalles => Set<CobroDetalle>();
    public DbSet<OpcionMenu> OpcionesMenu => Set<OpcionMenu>();
    public DbSet<RolOpcionMenu> RolesOpcionesMenu => Set<RolOpcionMenu>();
    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<Proveedor> Proveedores => Set<Proveedor>();
    public DbSet<SolicitudCompra> SolicitudesCompra => Set<SolicitudCompra>();
    public DbSet<SolicitudCompraDetalle> SolicitudesCompraDetalles => Set<SolicitudCompraDetalle>();
    public DbSet<CotizacionCompra> CotizacionesCompra => Set<CotizacionCompra>();
    public DbSet<CotizacionCompraDetalle> CotizacionesCompraDetalles => Set<CotizacionCompraDetalle>();
    public DbSet<OrdenCompra> OrdenesCompra => Set<OrdenCompra>();
    public DbSet<OrdenCompraDetalle> OrdenesCompraDetalles => Set<OrdenCompraDetalle>();
    public DbSet<RecepcionCompra> RecepcionesCompra => Set<RecepcionCompra>();
    public DbSet<RecepcionCompraDetalle> RecepcionesCompraDetalles => Set<RecepcionCompraDetalle>();
    public DbSet<DevolucionProveedor> DevolucionesProveedor => Set<DevolucionProveedor>();
    public DbSet<DevolucionProveedorDetalle> DevolucionesProveedorDetalles => Set<DevolucionProveedorDetalle>();
    public DbSet<Dispensacion> Dispensaciones => Set<Dispensacion>();
    public DbSet<DispensacionDetalle> DispensacionesDetalles => Set<DispensacionDetalle>();
    public DbSet<Cirugia> Cirugias => Set<Cirugia>();
    public DbSet<CirugiaGastoMaterial> CirugiasGastosMateriales => Set<CirugiaGastoMaterial>();
    
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        ConfigurarTablasIdentity(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    private static void ConfigurarTablasIdentity(ModelBuilder builder)
    {
        builder.Entity<Usuario>().ToTable("Usuarios");
        builder.Entity<Rol>().ToTable("Roles");

        builder.Entity<IdentityUserRole<int>>()
            .ToTable("UsuariosRoles");

        builder.Entity<IdentityUserClaim<int>>()
            .ToTable("UsuariosClaims");

        builder.Entity<IdentityUserLogin<int>>()
            .ToTable("UsuariosLogins");

        builder.Entity<IdentityRoleClaim<int>>()
            .ToTable("RolesClaims");

        builder.Entity<IdentityUserToken<int>>()
            .ToTable("UsuariosTokens");
    }
}