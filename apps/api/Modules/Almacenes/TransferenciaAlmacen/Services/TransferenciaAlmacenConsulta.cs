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

/// <summary>Consulta y mapeo de transferencias entre almacenes.</summary>
public sealed class TransferenciaAlmacenConsulta(AppDbContext dbContext)
{
    public async Task<PagedResult<TransferenciaAlmacenResponse>> ListarAsync(
        int? almacenOrigenId,
        int? almacenDestinoId,
        EstadoTransferenciaAlmacen? estado,
        string? search,
        PaginationRequest pagination,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext
            .TransferenciasAlmacen
            .AsNoTracking()
            .Where(x => x.Activo);

        if (almacenOrigenId.HasValue)
        {
            query = query.Where(x => x.AlmacenOrigenId == almacenOrigenId.Value);
        }

        if (almacenDestinoId.HasValue)
        {
            query = query.Where(x => x.AlmacenDestinoId == almacenDestinoId.Value);
        }

        if (estado.HasValue)
        {
            query = query.Where(x => x.Estado == estado.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var termino = search.Trim();
            query = query.Where(x =>
                x.Numero.Contains(termino) ||
                (x.Observacion != null && x.Observacion.Contains(termino)));
        }

        var totalItems = await query.CountAsync(cancellationToken);

        var page = pagination.ValidPage;
        var pageSize = pagination.ValidPageSize;

        var transferencias = await query
            .OrderByDescending(x => x.FechaSolicitud)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(x => x.AlmacenOrigen)
            .Include(x => x.AlmacenDestino)
            .ToListAsync(cancellationToken);

        var items = transferencias
            .Select(x => Mapear(
                x,
                x.AlmacenOrigen?.Nombre,
                x.AlmacenDestino?.Nombre,
                detalles: null))
            .ToList();

        return new PagedResult<TransferenciaAlmacenResponse>(
            items,
            page,
            pageSize,
            totalItems);
    }

    public async Task<TransferenciaAlmacenResponse> ObtenerAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext
            .TransferenciasAlmacen
            .AsNoTracking()
            .Include(x => x.AlmacenOrigen)
            .Include(x => x.AlmacenDestino)
            .Include(x => x.Detalles)
            .ThenInclude(d => d.Producto)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (entity is null || !entity.Activo)
        {
            throw new NotFoundException(nameof(TransferenciaEntity), id);
        }

        return Mapear(
            entity,
            entity.AlmacenOrigen?.Nombre,
            entity.AlmacenDestino?.Nombre,
            entity.Detalles);
    }

    public async Task<TransferenciaEntity> ObtenerCabeceraAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.TransferenciasAlmacen
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

        if (entity is null)
        {
            throw new NotFoundException(nameof(TransferenciaEntity), id);
        }

        return entity;
    }

    public async Task<TransferenciaEntity> ObtenerCabeceraConDetallesAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var entity = await dbContext.TransferenciasAlmacen
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

        if (entity is null)
        {
            throw new NotFoundException(nameof(TransferenciaEntity), id);
        }

        return entity;
    }

    internal static TransferenciaAlmacenResponse Mapear(
        TransferenciaEntity entity,
        string? nombreOrigen,
        string? nombreDestino,
        ICollection<TransferenciaDetalleEntity>? detalles)
    {
        var response = TransferenciaMapper.ToResponse(entity);
        return response with
        {
            AlmacenOrigenNombre = nombreOrigen,
            AlmacenDestinoNombre = nombreDestino,
            Detalles = (detalles ?? [])
            .Where(x => x.Activo)
            .Select(x => MapearDetalle(x))
            .ToList()
        };
    }

    internal static TransferenciaAlmacenDetalleResponse MapearDetalle(
        TransferenciaDetalleEntity entity)
    {
        var response = TransferenciaMapper.ToResponse(entity);
        return response with
        {
            ProductoNombre = entity.Producto?.Nombre
        };
    }
}
