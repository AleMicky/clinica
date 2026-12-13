using Clinica.Api.Shared.Abstractions;
using AlmacenEntity = Clinica.Api.Modules.Almacenes.Almacen.Entity.Almacen;
using ProductoEntity = Clinica.Api.Modules.Almacenes.Producto.Entity.Producto;
using ExistenciaPartidaEntity = Clinica.Api.Modules.Almacenes.ExistenciaPartida.Entity.ExistenciaPartida;

namespace Clinica.Api.Modules.Almacenes.Existencia.Entity;

public sealed class Existencia : AuditableEntity
{
    public int AlmacenId { get; set; }
    public AlmacenEntity Almacen { get; set; } = null!;

    public int ProductoId { get; set; }
    public ProductoEntity Producto { get; set; } = null!;

    public decimal Cantidad { get; set; } = 0;
    public decimal CantidadReservada { get; set; } = 0;

    public decimal CostoPromedio { get; set; } = 0;

    // Token de concurrencia: si dos usuarios modifican el mismo saldo a la vez, el segundo
    // guardado falla (409) en lugar de pisar el cambio del primero.
    public byte[] RowVersion { get; set; } = [];

    public decimal CantidadDisponible => Cantidad - CantidadReservada;

    public decimal ValorInventario => Cantidad * CostoPromedio;

    public ICollection<ExistenciaPartidaEntity> ExistenciasPartidas { get; set; } = new List<ExistenciaPartidaEntity>();
}

