namespace Clinica.Api.Shared.Constants;

/// <summary>Nombres de los roles sembrados por el sistema.</summary>
public static class RolNombres
{
    public const string Administrador = "ADMINISTRADOR";
    public const string Recepcion = "RECEPCION";
    public const string Caja = "CAJA";
    public const string Farmacia = "FARMACIA";
    public const string Almacen = "ALMACEN";
    public const string RecursosHumanos = "RECURSOS_HUMANOS";

    /// <summary>Rol operativo con privilegios de administración solo sobre Cajas.</summary>
    public const string AdminCaja = "ADMIN_CAJA";

    /// <summary>Caja central: ve y administra todas las cajas, turnos, arqueos y movimientos.</summary>
    public const string CajaCentral = "CAJA_CENTRAL";

    /// <summary>Tesorería: consulta de todas las cajas, reportes y liquidaciones (sin operar caja).</summary>
    public const string Tesoreria = "TESORERIA";

    /// <summary>Enfermería de internación: consulta pacientes y stock, consume insumos.</summary>
    public const string EnfermeriaInternacion = "ENFERMERIA_INTERNACION";

    /// <summary>Enfermería de quirófano: opera cirugías y consume insumos.</summary>
    public const string EnfermeriaQuirofano = "ENFERMERIA_QUIROFANO";

    /// <summary>Emergencias: consulta pacientes y stock, consume insumos.</summary>
    public const string Emergencias = "EMERGENCIAS";

    /// <summary>Alias aceptado como administrador total (compatibilidad).</summary>
    public const string Admin = "ADMIN";

    /// <summary>Roles que se consideran administrador total. Se comparan sin distinguir mayúsculas.</summary>
    public static readonly string[] Administradores = [Administrador, Admin];

    /// <summary>Roles con visibilidad sobre todas las cajas (además del administrador total).</summary>
    public static readonly string[] VisionGlobalCaja = [AdminCaja, CajaCentral, Tesoreria];

    /// <summary>Roles sembrados al inicializar la base de datos.</summary>
    public static readonly string[] Sembrados =
        [Administrador, Recepcion, Caja, Farmacia, Almacen, RecursosHumanos, CajaCentral, Tesoreria,
         EnfermeriaInternacion, EnfermeriaQuirofano, Emergencias];
}
