namespace Clinica.Api.Shared.Constants;

/// <summary>
/// Códigos de los datos maestros que los flujos automáticos (farmacia, caja, compras) esperan encontrar.
/// Los crean los seeds; el código de negocio ya no los crea al vuelo.
/// </summary>
public static class DatosMaestros
{
    public const string MonedaBaseCodigo = "BOB";

    public const string CategoriaServicioFarmaciaCodigo = "FAR";
    public const string ServicioFarmaciaCodigo = "FAR-DISP";

    /// <summary>Servicio con el que se cobran los insumos usados en emergencias e internaciones (se crea al primer uso).</summary>
    public const string ServicioInsumosAtencionCodigo = "INS-ATE";

    /// <summary>Servicio anterior de farmacia, aceptado para no romper datos ya existentes.</summary>
    public const string ServicioFarmaciaLegadoCodigo = "HOS-159";

    public const string PacienteMostradorHistoriaClinica = "HC-FARM-MOSTRADOR";
    public const string PacienteMostradorDocumento = "99999999";

    public const string TipoCajaIngreso = "ING";
    public const string TipoCajaEgreso = "EGR";
    public const string ConceptoIngresoOtros = "ING-OTR";
    public const string ConceptoEgresoDevolucion = "EGR-DEV";

    public static readonly string[] MetodosPagoBase = ["EFECTIVO", "TARJETA", "QR", "TRANSFERENCIA"];

    /// <summary>Tipos de movimiento de inventario que se generan desde otros módulos.</summary>
    public static readonly string[] TiposMovimientoInventarioIntegrados =
    [
        "RECEPCION_COMPRA", "DEVOLUCION_PROVEEDOR", "CONSUMO",
        "TRANSFERENCIA_ENTRADA", "TRANSFERENCIA_SALIDA",
        "DESPACHO_VENTA", "DISPENSACION_PACIENTE"
    ];
}
