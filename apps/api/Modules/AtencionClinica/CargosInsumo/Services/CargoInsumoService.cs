using Clinica.Api.Data;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Dtos;
using Clinica.Api.Modules.Almacenes.MovimientoInventario.Services;
using Clinica.Api.Modules.AtencionClinica.CargosInsumo.Dtos;
using Clinica.Api.Modules.AtencionClinica.CargosInsumo.Entity;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;
using Clinica.Api.Modules.Cajas.CobroMostrador.Dtos;
using Clinica.Api.Modules.Farmacia.Dispensacion.Dtos;
using Clinica.Api.Modules.Farmacia.Dispensacion.Services;
using Clinica.Api.Modules.Cajas.CobroMostrador.Services;
using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Shared.Constants;
using Clinica.Api.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.AtencionClinica.CargosInsumo.Services;

/// <summary>
/// Insumos usados en emergencias e internaciones. Se descuentan del almacén al registrarlos
/// (urgencias para emergencias, hospitalización para internaciones) y quedan por cobrar en Caja.
/// </summary>
public sealed class CargoInsumoService(
    AppDbContext dbContext,
    ICorrelativoService correlativoService,
    IMovimientoInventarioService movimientoInventarioService,
    ICobroMostradorService cobroMostradorService,
    IDispensacionConsultaService consultaStock) : ICargoInsumoService
{
    private const string AlmacenUrgencias = "ALM-URG";
    private const string AlmacenHospitalizacion = "ALM-HOSP";

    private DbSet<CargoInsumo> Entities => dbContext.Set<CargoInsumo>();

    public async Task<IReadOnlyCollection<CargoInsumoResponse>> ListarPorEmergenciaAsync(int emergenciaId, CancellationToken ct = default) =>
        await ListarAsync(x => x.EmergenciaId == emergenciaId, ct);

    public async Task<IReadOnlyCollection<CargoInsumoResponse>> ListarPorInternacionAsync(int internacionId, CancellationToken ct = default) =>
        await ListarAsync(x => x.InternacionId == internacionId, ct);

    private async Task<IReadOnlyCollection<CargoInsumoResponse>> ListarAsync(
        System.Linq.Expressions.Expression<Func<CargoInsumo, bool>> filtro, CancellationToken ct)
    {
        var items = await Consulta().AsNoTracking().Where(x => x.Activo).Where(filtro)
            .OrderByDescending(x => x.Fecha).ToListAsync(ct);
        return items.Select(Map).ToList();
    }

    public async Task<List<MedicamentoStockResponse>> ListarStockAsync(string origen, string? search, CancellationToken ct = default)
    {
        var codigo = origen.Equals("internacion", StringComparison.OrdinalIgnoreCase) ? AlmacenHospitalizacion : AlmacenUrgencias;
        var almacenId = await dbContext.Almacenes.Where(a => a.Codigo == codigo && a.Activo)
            .Select(a => (int?)a.Id).FirstOrDefaultAsync(ct)
            ?? throw new BusinessException($"No existe el almacén '{codigo}'. Ejecute los seeds (RunSeeds=true).");
        return await consultaStock.ListarMedicamentosStockAsync(almacenId, search, ct);
    }

    public async Task<decimal> PendienteDeCobroAsync(int? emergenciaId, int? internacionId, CancellationToken ct = default) =>
        await Entities.AsNoTracking()
            .Where(x => x.Activo && x.Estado == EstadoCargoInsumo.PendienteCobro &&
                        ((emergenciaId != null && x.EmergenciaId == emergenciaId) ||
                         (internacionId != null && x.InternacionId == internacionId)))
            .SumAsync(x => (decimal?)x.Total, ct) ?? 0m;

    public async Task<CargoInsumoResponse> RegistrarEnEmergenciaAsync(
        int emergenciaId, RegistrarCargoInsumoRequest request, CancellationToken ct = default)
    {
        var emergencia = await dbContext.Set<Emergencia>().AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == emergenciaId && x.Activo, ct)
            ?? throw new NotFoundException("Emergencia", emergenciaId);

        if (emergencia.Estado != EstadoEmergencia.EnAtencion)
            throw new ConflictException("Solo se registran insumos en una emergencia en atención.");

        return await RegistrarAsync(request, AlmacenUrgencias, emergencia.PacienteId, emergencia.AdmisionId,
            emergenciaId, null, $"Emergencia {emergencia.Numero}", ct);
    }

    public async Task<CargoInsumoResponse> RegistrarEnInternacionAsync(
        int internacionId, RegistrarCargoInsumoRequest request, CancellationToken ct = default)
    {
        var internacion = await dbContext.Set<Internacion>().AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == internacionId && x.Activo, ct)
            ?? throw new NotFoundException("Internacion", internacionId);

        if (internacion.Estado != EstadoInternacion.Activa)
            throw new ConflictException("Solo se registran insumos en una internación activa.");

        return await RegistrarAsync(request, AlmacenHospitalizacion, internacion.PacienteId, internacion.AdmisionId,
            null, internacionId, $"Internación {internacion.Numero}", ct);
    }

    private async Task<CargoInsumoResponse> RegistrarAsync(
        RegistrarCargoInsumoRequest request, string almacenCodigo, int pacienteId, int? admisionId,
        int? emergenciaId, int? internacionId, string origenTexto, CancellationToken ct)
    {
        if (request.Detalles.Count == 0)
            throw new BusinessException("Agregue al menos un insumo.");

        var almacen = await dbContext.Almacenes
            .FirstOrDefaultAsync(x => x.Codigo == almacenCodigo && x.Activo, ct)
            ?? throw new BusinessException($"No existe el almacén '{almacenCodigo}'. Ejecute los seeds (RunSeeds=true).");

        var ownsTx = dbContext.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await dbContext.Database.BeginTransactionAsync(ct) : null;

        var productoIds = request.Detalles.Select(d => d.ProductoId).Distinct().ToList();
        var precios = await dbContext.Productos.AsNoTracking()
            .Where(p => productoIds.Contains(p.Id) && p.Activo)
            .ToDictionaryAsync(p => p.Id, p => p.PrecioVenta, ct);

        var fecha = DateTime.UtcNow;
        var correlativo = await correlativoService.GenerarAsync(
            new GenerarCorrelativoRequest { Codigo = "CIN", Gestion = fecha.Year, Prefijo = "CIN", Longitud = 6 }, ct);

        var entity = new CargoInsumo
        {
            Numero = correlativo.NumeroFormateado,
            EmergenciaId = emergenciaId,
            InternacionId = internacionId,
            PacienteId = pacienteId,
            AdmisionId = admisionId,
            AlmacenId = almacen.Id,
            Fecha = fecha,
            Estado = EstadoCargoInsumo.PendienteCobro,
            Activo = true
        };

        foreach (var d in request.Detalles)
        {
            if (!precios.TryGetValue(d.ProductoId, out var precioVenta))
                throw new NotFoundException("Producto", d.ProductoId);

            var precio = d.PrecioUnitario ?? precioVenta;
            entity.Detalles.Add(new CargoInsumoDetalle
            {
                ProductoId = d.ProductoId,
                PartidaInventarioId = d.PartidaInventarioId,
                Cantidad = d.Cantidad,
                PrecioUnitario = precio,
                Total = Math.Round(precio * d.Cantidad, 2),
                Activo = true
            });
        }
        entity.Total = entity.Detalles.Sum(d => d.Total);

        // Salida de stock confirmada (valida existencias y deja el kárdex).
        var movimiento = await movimientoInventarioService.CrearIntegracionAsync(
            new MovimientoInventarioIntegracionRequest
            {
                TipoMovimiento = "DISPENSACION_PACIENTE",
                AlmacenId = almacen.Id,
                Fecha = fecha,
                TipoReferencia = "CARGO_INSUMO",
                Observacion = $"Insumos usados en {origenTexto} - {entity.Numero}",
                Detalles = entity.Detalles.Select(d => new MovimientoInventarioDetalleRequest
                {
                    ProductoId = d.ProductoId,
                    Cantidad = d.Cantidad,
                    CostoUnitario = d.PrecioUnitario,
                    PartidaInventarioId = d.PartidaInventarioId
                }).ToList()
            },
            confirmar: true,
            ct);
        entity.MovimientoInventarioId = movimiento.Id;

        Entities.Add(entity);
        await dbContext.SaveChangesAsync(ct);

        // Cobro pendiente en Caja; sin turno abierto queda sin comprobante y se reintenta con EnviarACajaAsync.
        entity.ComprobanteCobro = await cobroMostradorService.GenerarCobroPendienteAsync(ComoOrigenDeCobro(entity, origenTexto), ct);
        await dbContext.SaveChangesAsync(ct);

        if (tx is not null)
            await tx.CommitAsync(ct);

        return await ObtenerAsync(entity.Id, ct);
    }

    public async Task<CargoInsumoResponse> EnviarACajaAsync(int id, CancellationToken ct = default)
    {
        var entity = await Entities.Include(x => x.Detalles).FirstOrDefaultAsync(x => x.Id == id && x.Activo, ct)
            ?? throw new NotFoundException("CargoInsumo", id);

        if (entity.Estado != EstadoCargoInsumo.PendienteCobro)
            throw new ConflictException("Solo se envían a caja los cargos pendientes de cobro.");
        if (entity.ComprobanteCobro is not null)
            throw new ConflictException("El cargo ya fue enviado a caja.");

        var comprobante = await cobroMostradorService.GenerarCobroPendienteAsync(ComoOrigenDeCobro(entity, "Atención"), ct)
            ?? throw new ConflictException("No hay un turno de caja abierto para generar el cobro.");

        entity.ComprobanteCobro = comprobante;
        await dbContext.SaveChangesAsync(ct);
        return await ObtenerAsync(id, ct);
    }

    public async Task<CargoInsumoResponse> AnularAsync(int id, AnularCargoInsumoRequest request, CancellationToken ct = default)
    {
        var ownsTx = dbContext.Database.CurrentTransaction is null;
        await using var tx = ownsTx ? await dbContext.Database.BeginTransactionAsync(ct) : null;

        var entity = await Entities.Include(x => x.Detalles).FirstOrDefaultAsync(x => x.Id == id && x.Activo, ct)
            ?? throw new NotFoundException("CargoInsumo", id);

        if (entity.Estado == EstadoCargoInsumo.Anulado)
            throw new ConflictException("El cargo ya está anulado.");
        if (entity.Estado == EstadoCargoInsumo.Pagado)
            throw new ConflictException("El cargo ya fue pagado: anule el cobro en Caja antes de anularlo.");

        var motivo = request.MotivoAnulacion.Trim();

        if (entity.MovimientoInventarioId.HasValue)
        {
            await movimientoInventarioService.AnularAsync(
                entity.MovimientoInventarioId.Value,
                new AnularMovimientoInventarioRequest { MotivoAnulacion = $"Anulación de {entity.Numero}: {motivo}" },
                ct);
        }

        await cobroMostradorService.RevertirAsync(ComoOrigenDeCobro(entity, "Atención"), motivo, ct);

        entity.Estado = EstadoCargoInsumo.Anulado;
        entity.MotivoAnulacion = motivo;
        await dbContext.SaveChangesAsync(ct);

        if (tx is not null)
            await tx.CommitAsync(ct);

        return await ObtenerAsync(id, ct);
    }

    private async Task<CargoInsumoResponse> ObtenerAsync(int id, CancellationToken ct)
    {
        var entity = await Consulta().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.Activo, ct)
            ?? throw new NotFoundException("CargoInsumo", id);
        return Map(entity);
    }

    private IQueryable<CargoInsumo> Consulta() =>
        Entities.Include(x => x.Almacen).Include(x => x.Detalles).ThenInclude(d => d.Producto);

    private static OrigenCobroMostrador ComoOrigenDeCobro(CargoInsumo e, string origenTexto) => new()
    {
        Numero = e.Numero,
        Descripcion = "Insumos de atención",
        Etiqueta = origenTexto,
        ServicioCodigo = DatosMaestros.ServicioInsumosAtencionCodigo,
        ServicioNombre = "Insumos usados en emergencia e internación",
        ConceptoIngresoCodigo = "ING-OTR",
        ConceptoIngresoNombre = "Cobro de insumos de atención",
        PacienteId = e.PacienteId,
        AdmisionId = e.AdmisionId,
        Subtotal = e.Total,
        Descuento = 0m,
        Total = e.Total,
        ComprobanteCobro = e.ComprobanteCobro,
        FechaCobro = e.FechaCobro
    };

    private static CargoInsumoResponse Map(CargoInsumo x) => new()
    {
        Id = x.Id,
        Numero = x.Numero,
        EmergenciaId = x.EmergenciaId,
        InternacionId = x.InternacionId,
        PacienteId = x.PacienteId,
        AlmacenId = x.AlmacenId,
        AlmacenNombre = x.Almacen.Nombre,
        Fecha = x.Fecha,
        Total = x.Total,
        Estado = x.Estado,
        ComprobanteCobro = x.ComprobanteCobro,
        FechaCobro = x.FechaCobro,
        MotivoAnulacion = x.MotivoAnulacion,
        Detalles = x.Detalles.Where(d => d.Activo).Select(d => new CargoInsumoDetalleResponse
        {
            Id = d.Id,
            ProductoId = d.ProductoId,
            ProductoNombre = d.Producto.Nombre,
            PartidaInventarioId = d.PartidaInventarioId,
            Cantidad = d.Cantidad,
            PrecioUnitario = d.PrecioUnitario,
            Total = d.Total
        }).ToList(),
        Activo = x.Activo,
        FechaCreacion = x.FechaCreacion,
        FechaModificacion = x.FechaModificacion,
        CreadoPor = x.CreadoPor,
        ModificadoPor = x.ModificadoPor
    };
}
