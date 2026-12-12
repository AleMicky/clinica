namespace Clinica.Api.Shared.Authorization;

/// <summary>
/// Códigos de las opciones de menú (<c>OpcionMenu.Codigo</c>) que gobiernan el acceso a los endpoints.
/// Deben coincidir con <c>Data/Seed/OpcionMenuSeed.cs</c>; una prueba lo verifica.
/// </summary>
public static class MenuCodes
{
    // Clínica y servicios
    public const string Pacientes = "PACIENTES";
    public const string Admisiones = "ADMISIONES";
    public const string ReportesAdmisiones = "REPORTES_ADMISIONES";
    public const string CategoriasServicios = "CATEGORIAS_SERVICIOS";
    public const string Tarifarios = "TARIFARIOS";
    public const string Convenios = "CONVENIOS";

    // Caja y ventas
    public const string Ventas = "VENTAS";
    public const string ReportesVentas = "REPORTES_VENTAS";
    public const string Cobros = "COBROS";
    public const string ReportesCobros = "REPORTES_COBROS";
    public const string ArqueosCierres = "ARQUEOS_CIERRES";
    public const string MiTurnoCaja = "MI_TURNO_CAJA";
    public const string TurnosCaja = "TUR-CA";
    public const string MovimientosCaja = "MOVIMIENTOS_CAJA";
    public const string ReportesMovimientos = "REPORTES_MOVIMIENTOS";
    public const string PuntosCaja = "PUNTOS_CAJA";
    public const string TiposMovimientoCaja = "TIPOS_MOVIMIENTO_CAJA";
    public const string Liquidaciones = "LIQUIDACIONES";

    // Atención clínica (solo permiso, sin pantalla todavía)
    public const string Internacion = "INTERNACION";
    public const string Emergencias = "EMERGENCIAS";
    public const string Camas = "CAMAS";

    // Almacenes
    public const string AlmacenPuntos = "ALMACEN_PUNTOS";
    public const string CategoriasProducto = "CATEGORIAS_PRODUCTO";
    public const string Marcas = "MARCAS";
    public const string Productos = "PRODUCTOS";
    public const string ReporteProductos = "REPORTE_PRODUCTOS";
    public const string Existencias = "EXISTENCIAS";
    public const string ExistenciasPartidas = "EXISTENCIAS_PARTIDAS";
    public const string TiposMovimiento = "TIPOS_MOVIMIENTO";
    public const string MovimientosInventario = "MOVIMIENTOS_INVENTARIO";
    public const string TransferenciasAlmacen = "TRANSFERENCIAS_ALMACEN";
    public const string AjustesInventario = "AJUSTES_INVENTARIO";
    public const string BajasInventario = "BAJAS_INVENTARIO";
    public const string ConsumosInternos = "CONSUMOS_INTERNOS";
    public const string InventariosFisicos = "INVENTARIOS_FISICOS";

    // Farmacia y quirófano
    public const string FarmaciaDispensaciones = "FARMACIA_DISPENSACIONES";
    public const string QuirofanoCirugias = "QUIROFANO_CIRUGIAS";

    // Compras
    public const string Proveedores = "PROVEEDORES";
    public const string SolicitudesCompra = "SOLICITUDES_COMPRA";
    public const string CotizacionesCompra = "COTIZACIONES_COMPRA";
    public const string OrdenesCompra = "ORDENES_COMPRA";
    public const string RecepcionesCompra = "RECEPCIONES_COMPRA";
    public const string DevolucionesProveedor = "DEVOLUCIONES_PROVEEDOR";

    // Recursos humanos
    public const string Empleados = "EMPLEADOS";
    public const string Medicos = "MEDICOS";
    public const string AsignacionesEmpleado = "ASIGNACIONES_EMPLEADO";
    public const string Cargos = "CARGOS";
    public const string Especialidades = "ESPECIALIDADES";
    public const string Areas = "AREAS";
    public const string TiposArea = "TIPOS_AREA";

    // Seguridad y parámetros
    public const string Usuarios = "USUARIOS";
    public const string Personas = "PERSONAS";
    public const string Catalogos = "CATALOGOS";
    public const string Monedas = "MONEDAS";
    public const string MetodosPago = "METODOS_PAGO";
    public const string BancosCuentas = "BANCOS_CUENTAS";
    public const string TipoCambio = "TIPO_CAMBIO";
    public const string UnidadesMedida = "UNIDADES_MEDIDA";

    // Conjuntos que comparten lectura entre módulos (p. ej. un formulario consulta datos de otro módulo)

    /// <summary>Quién puede consultar existencias, lotes, kardex y reservas de stock.</summary>
    public static readonly string[] LecturaStock =
    [
        Existencias, ExistenciasPartidas, ReporteProductos, MovimientosInventario, TransferenciasAlmacen,
        AjustesInventario, BajasInventario, ConsumosInternos, InventariosFisicos, FarmaciaDispensaciones,
        QuirofanoCirugias, RecepcionesCompra, DevolucionesProveedor, Internacion, Emergencias
    ];

    public static readonly string[] Compras =
    [
        Proveedores, SolicitudesCompra, CotizacionesCompra, OrdenesCompra, RecepcionesCompra, DevolucionesProveedor
    ];

    /// <summary>Quién necesita consultar datos de pacientes y admisiones.</summary>
    public static readonly string[] LecturaPacientes =
    [
        Pacientes, Admisiones, ReportesAdmisiones, Ventas, Cobros, FarmaciaDispensaciones, QuirofanoCirugias, Internacion, Emergencias
    ];

    public static readonly string[] OperacionCaja =
    [
        Cobros, ReportesCobros, ArqueosCierres, MiTurnoCaja, TurnosCaja, MovimientosCaja, ReportesMovimientos
    ];
}
