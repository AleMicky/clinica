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

    /// <summary>Alias aceptado como administrador total (compatibilidad).</summary>
    public const string Admin = "ADMIN";

    /// <summary>Roles que se consideran administrador total. Se comparan sin distinguir mayúsculas.</summary>
    public static readonly string[] Administradores = [Administrador, Admin];

    /// <summary>Roles sembrados al inicializar la base de datos.</summary>
    public static readonly string[] Sembrados =
        [Administrador, Recepcion, Caja, Farmacia, Almacen, RecursosHumanos];
}
