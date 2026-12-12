using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.Almacen.Entity;
using Clinica.Api.Modules.Almacenes.Existencia.Services;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Entity;
using Clinica.Api.Modules.Almacenes.TipoMovimientoInventario.Enums;
using Clinica.Api.Modules.Cajas.CobroMostrador.Dtos;
using Clinica.Api.Modules.Cajas.CobroMostrador.Services;
using Clinica.Api.Modules.Cajas.Cobro.Entity;
using Clinica.Api.Modules.Farmacia.Dispensacion.Dtos;
using Clinica.Api.Modules.Farmacia.Dispensacion.Entity;
using Clinica.Api.Modules.Farmacia.Dispensacion.Enums;
using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Modules.Parametros.MetodoPago.Entity;
using Clinica.Api.Modules.Recepcion.Admision.Entity;
using Clinica.Api.Modules.Recepcion.Pacientes.Entity;
using Clinica.Api.Modules.Seguridad.Personas.Entity;
using Clinica.Api.Modules.Ventas.Venta.Entity;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.Farmacia.Dispensacion.Services;

/// <summary>Lectura de dispensaciones: listado, detalle, métricas y stock disponible para dispensar.</summary>
public sealed class DispensacionConsultaService(
    AppDbContext dbContext,
    ICurrentUserService currentUserService
) : IDispensacionConsultaService
{
    public async Task<PagedResult<DispensacionResponse>> ListarAsync(
        PaginationRequest pagination,
        string? search = null,
        EstadoDispensacion? estado = null,
        TipoDispensacion? tipo = null,
        int? almacenId = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Set<Entity.Dispensacion>()
            .AsNoTracking()
            .Include(x => x.Almacen)
            .Include(x => x.Paciente).ThenInclude(p => p!.Persona)
            .Include(x => x.Medico).ThenInclude(m => m!.Empleado).ThenInclude(e => e.Persona)
            .Include(x => x.Admision)
            .Include(x => x.MovimientoInventario)
            .Include(x => x.Detalles).ThenInclude(d => d.Producto)
            .Where(x => x.Activo);

        var esAdmin = currentUserService.IsAdministrador;
        if (!esAdmin)
        {
            var currentUserName = currentUserService.UserName;
            if (string.IsNullOrWhiteSpace(currentUserName))
            {
                return new PagedResult<DispensacionResponse>(
                    [],
                    pagination.ValidPage,
                    pagination.ValidPageSize,
                    0);
            }

            query = query.Where(x => x.CreadoPor == currentUserName);
        }

        if (almacenId.HasValue && almacenId.Value > 0)
        {
            query = query.Where(x => x.AlmacenId == almacenId.Value);
        }

        if (estado.HasValue)
        {
            query = query.Where(x => x.Estado == estado.Value);
        }

        if (tipo.HasValue)
        {
            query = query.Where(x => x.Tipo == tipo.Value);
        }

        if (fechaDesde.HasValue)
        {
            var desdeDt = fechaDesde.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(x => x.Fecha >= desdeDt);
        }

        if (fechaHasta.HasValue)
        {
            var hastaDt = fechaHasta.Value.ToDateTime(TimeOnly.MaxValue);
            query = query.Where(x => x.Fecha <= hastaDt);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(x =>
                x.Numero.ToLower().Contains(term) ||
                (x.ClienteNombre != null && x.ClienteNombre.ToLower().Contains(term)) ||
                (x.ClienteDocumento != null && x.ClienteDocumento.ToLower().Contains(term)) ||
                (x.Paciente != null && (
                    x.Paciente.Persona.Nombres.ToLower().Contains(term) ||
                    x.Paciente.Persona.ApellidoPaterno.ToLower().Contains(term) ||
                    x.Paciente.Persona.NumeroDocumento.ToLower().Contains(term) ||
                    x.Paciente.NumeroHistoriaClinica.ToLower().Contains(term)
                )));
        }

        var totalItems = await query.CountAsync(cancellationToken);
        var offset = (pagination.ValidPage - 1) * pagination.ValidPageSize;

        var entities = await query
            .OrderByDescending(x => x.Fecha)
            .ThenByDescending(x => x.Id)
            .Skip(offset)
            .Take(pagination.ValidPageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<DispensacionResponse>(
            entities.Select(MapearResponse).ToList(),
            pagination.ValidPage,
            pagination.ValidPageSize,
            totalItems);
    }

    public async Task<DispensacionResponse> ObtenerPorIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await dbContext.Set<Entity.Dispensacion>()
            .AsNoTracking()
            .Include(x => x.Almacen)
            .Include(x => x.Paciente).ThenInclude(p => p!.Persona)
            .Include(x => x.Medico).ThenInclude(m => m!.Empleado).ThenInclude(e => e.Persona)
            .Include(x => x.Admision)
            .Include(x => x.MovimientoInventario)
            .Include(x => x.Detalles).ThenInclude(d => d.Producto)
            .Include(x => x.Detalles).ThenInclude(d => d.PartidaInventario)
            .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

        if (entity is null)
        {
            throw new NotFoundException(nameof(Entity.Dispensacion), id);
        }

        return MapearResponse(entity);
    }

    public async Task<DispensacionMetricsResponse> ObtenerMetricasAsync(
        int? almacenId = null,
        DateOnly? fechaDesde = null,
        DateOnly? fechaHasta = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Set<Entity.Dispensacion>()
            .AsNoTracking()
            .Where(x => x.Activo);

        var esAdmin = currentUserService.IsAdministrador;
        if (!esAdmin)
        {
            var currentUserName = currentUserService.UserName;
            if (string.IsNullOrWhiteSpace(currentUserName))
            {
                return new DispensacionMetricsResponse();
            }

            query = query.Where(x => x.CreadoPor == currentUserName);
        }

        if (almacenId.HasValue && almacenId.Value > 0)
        {
            query = query.Where(x => x.AlmacenId == almacenId.Value);
        }

        if (fechaDesde.HasValue)
        {
            var desdeDt = fechaDesde.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(x => x.Fecha >= desdeDt);
        }

        if (fechaHasta.HasValue)
        {
            var hastaDt = fechaHasta.Value.ToDateTime(TimeOnly.MaxValue);
            query = query.Where(x => x.Fecha <= hastaDt);
        }

        var list = await query.Select(x => new
        {
            x.Estado,
            x.Total
        }).ToListAsync(cancellationToken);

        return new DispensacionMetricsResponse
        {
            TotalDispensaciones = list.Count,
            TotalPendientesPago = list.Count(x => x.Estado == EstadoDispensacion.PendientePago),
            TotalPagadas = list.Count(x => x.Estado == EstadoDispensacion.Pagado),
            TotalEntregadas = list.Count(x => x.Estado == EstadoDispensacion.Entregado),
            MontoTotalRecaudado = list.Where(x => x.Estado == EstadoDispensacion.Pagado || x.Estado == EstadoDispensacion.Entregado).Sum(x => x.Total),
            MontoTotalPendiente = list.Where(x => x.Estado == EstadoDispensacion.PendientePago).Sum(x => x.Total)
        };
    }

    public async Task<List<MedicamentoStockResponse>> ListarMedicamentosStockAsync(
        int almacenId,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var existenciasQuery = dbContext.Existencias
            .AsNoTracking()
            .Include(x => x.Producto)
                .ThenInclude(p => p.Marca)
            .Include(x => x.Producto)
                .ThenInclude(p => p.CategoriaProducto)
            .Include(x => x.Producto)
                .ThenInclude(p => p.UnidadMedida)
            .Where(x => x.AlmacenId == almacenId && x.Activo && x.Cantidad > 0);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var pattern = $"%{term}%";
            existenciasQuery = existenciasQuery.Where(x =>
                EF.Functions.Like(x.Producto.Nombre ?? string.Empty, pattern) ||
                EF.Functions.Like(x.Producto.Codigo ?? string.Empty, pattern) ||
                EF.Functions.Like(x.Producto.Marca != null ? x.Producto.Marca.Nombre ?? string.Empty : string.Empty, pattern) ||
                EF.Functions.Like(x.Producto.CategoriaProducto != null ? x.Producto.CategoriaProducto.Nombre ?? string.Empty : string.Empty, pattern));
        }

        var existencias = await existenciasQuery
            .OrderBy(x => x.Producto.Nombre)
            .ToListAsync(cancellationToken);

        var existenciaIds = existencias.Select(e => e.Id).ToList();

        var partidas = await dbContext.ExistenciasPartidas
            .AsNoTracking()
            .Include(ep => ep.PartidaInventario)
            .Include(ep => ep.Existencia)
            .Where(ep => existenciaIds.Contains(ep.ExistenciaId) && ep.Activo && ep.Cantidad > 0)
            .OrderBy(ep => ep.PartidaInventario.FechaVencimiento)
            .ToListAsync(cancellationToken);

        var result = new List<MedicamentoStockResponse>();

        foreach (var ex in existencias)
        {
            var lotesProducto = partidas
                .Where(p => p.ExistenciaId == ex.Id)
                .Select(p => new LoteMedicamentoStockResponse
                {
                    PartidaInventarioId = p.PartidaInventarioId,
                    Lote = p.PartidaInventario.NumeroPartida ?? string.Empty,
                    FechaVencimiento = p.PartidaInventario.FechaVencimiento.HasValue ? p.PartidaInventario.FechaVencimiento.Value.ToDateTime(TimeOnly.MinValue) : null,
                    CantidadFisica = p.Cantidad,
                    CantidadReservada = p.CantidadReservada,
                    CantidadDisponible = Math.Max(0m, p.Cantidad - p.CantidadReservada)
                })
                .ToList();

            var precio = ex.Producto.PrecioVenta > 0
                ? ex.Producto.PrecioVenta
                : (ex.CostoPromedio > 0 ? Math.Round(ex.CostoPromedio * 1.30m, 2) : 0m);

            result.Add(new MedicamentoStockResponse
            {
                ProductoId = ex.ProductoId,
                Codigo = ex.Producto.Codigo ?? string.Empty,
                Nombre = ex.Producto.Nombre ?? string.Empty,
                Marca = ex.Producto.Marca?.Nombre ?? string.Empty,
                Categoria = ex.Producto.CategoriaProducto?.Nombre,
                UnidadMedida = ex.Producto.UnidadMedida?.Nombre,
                StockFisico = ex.Cantidad,
                StockReservado = ex.CantidadReservada,
                StockDisponible = Math.Max(0m, ex.Cantidad - ex.CantidadReservada),
                PrecioReferencial = precio,
                Lotes = lotesProducto
            });
        }

        return result;
    }

    private static DispensacionResponse MapearResponse(Entity.Dispensacion entity)
    {
        string? pacienteNom = null;
        string? pacienteDoc = null;
        string? pacienteHc = null;

        if (entity.Paciente?.Persona != null)
        {
            pacienteNom = $"{entity.Paciente.Persona.Nombres} {entity.Paciente.Persona.ApellidoPaterno} {entity.Paciente.Persona.ApellidoMaterno}".Trim();
            pacienteDoc = entity.Paciente.Persona.NumeroDocumento;
            pacienteHc = entity.Paciente.NumeroHistoriaClinica;
        }

        string? medicoNom = null;
        if (entity.Medico?.Empleado?.Persona != null)
        {
            medicoNom = $"Dr(a). {entity.Medico.Empleado.Persona.Nombres} {entity.Medico.Empleado.Persona.ApellidoPaterno}".Trim();
        }

        return new DispensacionResponse
        {
            Id = entity.Id,
            Numero = entity.Numero,
            Tipo = entity.Tipo,
            Estado = entity.Estado,
            Fecha = entity.Fecha,
            AlmacenId = entity.AlmacenId,
            AlmacenNombre = entity.Almacen?.Nombre ?? string.Empty,
            PacienteId = entity.PacienteId,
            PacienteNombre = pacienteNom,
            PacienteDocumento = pacienteDoc,
            PacienteHistoriaClinica = pacienteHc,
            ClienteNombre = entity.ClienteNombre,
            ClienteDocumento = entity.ClienteDocumento,
            MedicoId = entity.MedicoId,
            MedicoNombre = medicoNom,
            AdmisionId = entity.AdmisionId,
            AdmisionNumero = entity.Admision?.Numero,
            Subtotal = entity.Subtotal,
            Descuento = entity.Descuento,
            Total = entity.Total,
            Observaciones = entity.Observaciones,
            FechaCobro = entity.FechaCobro,
            UsuarioCobro = entity.UsuarioCobro,
            MetodoPago = entity.MetodoPago,
            ComprobanteCobro = entity.ComprobanteCobro,
            FechaEntrega = entity.FechaEntrega,
            UsuarioEntrega = entity.UsuarioEntrega,
            MovimientoInventarioId = entity.MovimientoInventarioId,
            MovimientoInventarioNumero = entity.MovimientoInventario?.Numero,
            MotivoAnulacion = entity.MotivoAnulacion,
            Activo = entity.Activo,
            FechaCreacion = entity.FechaCreacion,
            FechaModificacion = entity.FechaModificacion,
            CreadoPor = entity.CreadoPor,
            ModificadoPor = entity.ModificadoPor,
            Detalles = entity.Detalles.Where(d => d.Activo).Select(d => new DispensacionDetalleResponse
            {
                Id = d.Id,
                ProductoId = d.ProductoId,
                ProductoCodigo = d.Producto?.Codigo ?? string.Empty,
                ProductoNombre = d.Producto?.Nombre ?? string.Empty,
                PartidaInventarioId = d.PartidaInventarioId,
                Lote = d.Lote,
                FechaVencimiento = d.FechaVencimiento,
                Cantidad = d.Cantidad,
                PrecioUnitario = d.PrecioUnitario,
                Descuento = d.Descuento,
                Total = d.Total,
                Indicaciones = d.Indicaciones
            }).ToList()
        };
    }
}
