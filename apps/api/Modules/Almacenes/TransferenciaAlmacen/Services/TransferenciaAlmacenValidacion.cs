using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Dtos;
using Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Enums;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using AlmacenEntity = Clinica.Api.Modules.Almacenes.Almacen.Entity.Almacen;
using ProductoEntity = Clinica.Api.Modules.Almacenes.Producto.Entity.Producto;
using TransferenciaDetalleEntity =
    Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Entity.TransferenciaAlmacenDetalle;
using TransferenciaEntity = Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Entity.TransferenciaAlmacen;
using TransferenciaMapper = Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Mappers.TransferenciaAlmacenMapper;

namespace Clinica.Api.Modules.Almacenes.TransferenciaAlmacen.Services;

/// <summary>Validaciones de encabezado y detalles, y aplicación de cantidades en cada transición.</summary>
public sealed class TransferenciaAlmacenValidacion(AppDbContext dbContext)
{
    public async Task ValidarEncabezadoAsync(
        int almacenOrigenId,
        int almacenDestinoId,
        int? idExcluido,
        CancellationToken cancellationToken)
    {
        var paresAlmacenes = await dbContext.Almacenes
            .Where(x => x.Activo && (x.Id == almacenOrigenId || x.Id == almacenDestinoId))
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        if (!paresAlmacenes.Contains(almacenOrigenId))
        {
            throw new NotFoundException(nameof(AlmacenEntity), almacenOrigenId);
        }

        if (!paresAlmacenes.Contains(almacenDestinoId))
        {
            throw new NotFoundException(nameof(AlmacenEntity), almacenDestinoId);
        }

        if (almacenOrigenId == almacenDestinoId)
        {
            throw new BusinessException(
                "El almacén de origen y destino deben ser distintos.");
        }
        
    }

    public async Task ValidarDetallesAsync(
        IReadOnlyCollection<TransferenciaAlmacenDetalleRequest> detalles,
        CancellationToken cancellationToken)
    {
        var productoIds = detalles.Select(x => x.ProductoId).Distinct().ToList();

        var productosActivos = await dbContext.Productos
            .Where(x => productoIds.Contains(x.Id) && x.Activo)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        foreach (var detalle in detalles)
        {
            if (detalle.CantidadSolicitada <= 0)
            {
                throw new BusinessException(
                    "La cantidad solicitada de cada detalle debe ser mayor que cero.");
            }

            if (!productosActivos.Contains(detalle.ProductoId))
            {
                throw new NotFoundException(nameof(ProductoEntity), detalle.ProductoId);
            }
        }
    }

    internal static void AplicarCantidades(
        TransferenciaEntity entity,
        IReadOnlyCollection<TransferenciaDetalleCantidadRequest> cantidades,
        EstadoTransferenciaAlmacen estado)
    {
        var porId = entity.Detalles
            .Where(x => x.Activo)
            .ToDictionary(x => x.Id);

        var vistos = new HashSet<int>();

        foreach (var item in cantidades)
        {
            if (item.Cantidad < 0)
            {
                throw new BusinessException(
                    "Las cantidades de la transición no pueden ser negativas.");
            }

            if (!porId.TryGetValue(item.DetalleId, out var detalle))
            {
                throw new NotFoundException(
                    nameof(TransferenciaDetalleEntity),
                    item.DetalleId);
            }

            vistos.Add(item.DetalleId);

            switch (estado)
            {
                case EstadoTransferenciaAlmacen.Aprobada:
                    detalle.CantidadAprobada = item.Cantidad;
                    break;
                case EstadoTransferenciaAlmacen.Despachada:
                    detalle.CantidadDespachada = item.Cantidad;
                    break;
                case EstadoTransferenciaAlmacen.Recibida:
                    detalle.CantidadRecibida = item.Cantidad;
                    break;
            }
        }
    }
}
