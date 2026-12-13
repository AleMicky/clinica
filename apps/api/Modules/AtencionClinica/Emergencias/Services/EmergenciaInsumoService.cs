using Clinica.Api.Data;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Dtos;
using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Modules.Farmacia.Dispensacion.Dtos;
using Clinica.Api.Modules.Farmacia.Dispensacion.Enums;
using Clinica.Api.Modules.Farmacia.Dispensacion.Services;
using Clinica.Api.Shared.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.AtencionClinica.Emergencias.Services;

/// <summary>
/// Insumos y medicamentos usados en una emergencia. Cada uno genera una dispensación de tipo Urgencia:
/// se carga a la admisión de la emergencia (se crea si falta) y se entrega al instante, descontando el stock.
/// El cobro se hace al dar el alta, junto con los servicios, desde la venta de esa admisión.
/// </summary>
public sealed class EmergenciaInsumoService(
    AppDbContext dbContext,
    IDispensacionService dispensacionService,
    EmergenciaAdmision admisiones) : IEmergenciaInsumoService
{
    private DbSet<EmergenciaInsumo> Entities => dbContext.Set<EmergenciaInsumo>();

    public async Task<IReadOnlyList<EmergenciaInsumoResponse>> ListarAsync(int emergenciaId, CancellationToken ct = default)
    {
        await ObtenerEmergenciaAsync(emergenciaId, ct);

        var items = await Entities.AsNoTracking()
            .Include(x => x.Almacen).Include(x => x.Producto).Include(x => x.Dispensacion)
            .Where(x => x.Activo && x.EmergenciaId == emergenciaId)
            .OrderBy(x => x.Fecha).ThenBy(x => x.Id)
            .ToListAsync(ct);

        return items.Select(Map).ToList();
    }

    public async Task<EmergenciaInsumoResponse> RegistrarAsync(
        int emergenciaId, RegistrarEmergenciaInsumoRequest request, CancellationToken ct = default)
    {
        var ownsTransaction = dbContext.Database.CurrentTransaction is null;
        await using var tx = ownsTransaction ? await dbContext.Database.BeginTransactionAsync(ct) : null;

        var emergencia = await ObtenerEmergenciaAsync(emergenciaId, ct);
        await admisiones.ValidarAdmiteCargosAsync(emergencia, "insumos", ct);

        if (request.Cantidad <= 0)
            throw new BusinessException("La cantidad debe ser mayor que cero.");

        if (!await dbContext.Almacenes.AnyAsync(x => x.Id == request.AlmacenId && x.Activo, ct))
            throw new NotFoundException("Almacen", request.AlmacenId);

        var producto = await dbContext.Productos.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.ProductoId && x.Activo, ct)
            ?? throw new NotFoundException("Producto", request.ProductoId);

        // La admisión es la cuenta de la emergencia: se crea si no existe y debe seguir abierta.
        var admision = await admisiones.AsegurarAsync(emergencia, ct);

        // Reserva el stock (falla si no alcanza) y genera el cobro o el cargo en la admisión.
        var dispensacion = await dispensacionService.CrearAsync(new CreateDispensacionRequest
        {
            Tipo = TipoDispensacion.Urgencia,
            AlmacenId = request.AlmacenId,
            PacienteId = emergencia.PacienteId,
            AdmisionId = admision.Id,
            Observaciones = $"Emergencia {emergencia.Numero}",
            Detalles =
            [
                new DispensacionDetalleRequest
                {
                    ProductoId = request.ProductoId,
                    Cantidad = request.Cantidad,
                    PrecioUnitario = producto.PrecioVenta
                }
            ]
        }, ct);

        // Al cargarse a la admisión la dispensación nace autorizada: se entrega al instante y sale del almacén.
        if (dispensacion.Estado == EstadoDispensacion.Pagado)
            await dispensacionService.EntregarMedicamentosAsync(dispensacion.Id, ct);

        var entity = new EmergenciaInsumo
        {
            EmergenciaId = emergencia.Id,
            AlmacenId = request.AlmacenId,
            ProductoId = request.ProductoId,
            Cantidad = request.Cantidad,
            PrecioUnitario = producto.PrecioVenta,
            Observacion = string.IsNullOrWhiteSpace(request.Observacion) ? null : request.Observacion.Trim(),
            Fecha = DateTime.UtcNow,
            Estado = EstadoEmergenciaInsumo.Registrado,
            DispensacionId = dispensacion.Id,
            Activo = true
        };
        await Entities.AddAsync(entity, ct);
        await dbContext.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        return await ObtenerAsync(entity.Id, ct);
    }

    public async Task<IReadOnlyList<EmergenciaInsumoResponse>> RegistrarLoteAsync(
        int emergenciaId, RegistrarEmergenciaInsumosLoteRequest request, CancellationToken ct = default)
    {
        if (request.Insumos.Count == 0)
            throw new BusinessException("Agregue al menos un producto.");

        var ownsTransaction = dbContext.Database.CurrentTransaction is null;
        await using var tx = ownsTransaction ? await dbContext.Database.BeginTransactionAsync(ct) : null;

        // Cada producto genera su propia dispensación (se anulan por separado); la transacción exterior
        // hace que todo se confirme junto. Las reservas son acumulativas, así que repetir un producto
        // también valida el stock del conjunto.
        var resultado = new List<EmergenciaInsumoResponse>();
        foreach (var insumo in request.Insumos)
            resultado.Add(await RegistrarAsync(emergenciaId, insumo, ct));

        if (tx is not null) await tx.CommitAsync(ct);
        return resultado;
    }

    public async Task<EmergenciaInsumoResponse> AnularAsync(
        int emergenciaId, int insumoId, AnularEmergenciaInsumoRequest request, CancellationToken ct = default)
    {
        var ownsTransaction = dbContext.Database.CurrentTransaction is null;
        await using var tx = ownsTransaction ? await dbContext.Database.BeginTransactionAsync(ct) : null;

        var entity = await Entities
            .FirstOrDefaultAsync(x => x.Id == insumoId && x.EmergenciaId == emergenciaId && x.Activo, ct)
            ?? throw new NotFoundException("EmergenciaInsumo", insumoId);

        // Enviada la cuenta a caja, el cargo ya está facturado y no se puede retirar desde aquí.
        var emergencia = await ObtenerEmergenciaAsync(emergenciaId, ct);
        if (emergencia.AdmisionId is int admisionId)
            EmergenciaAdmision.ValidarAbierta(await dbContext.Admisiones.FirstAsync(x => x.Id == admisionId, ct));

        if (entity.Estado == EstadoEmergenciaInsumo.Anulado)
            throw new ConflictException("El insumo ya está anulado.");

        var motivo = request.MotivoAnulacion.Trim();

        // La dispensación libera la reserva o devuelve el stock, y revierte el cobro o el cargo.
        if (entity.DispensacionId is int dispensacionId)
        {
            await dispensacionService.AnularAsync(
                dispensacionId,
                new AnularDispensacionRequest { MotivoAnulacion = $"Insumo de emergencia anulado: {motivo}" },
                ct);
        }

        entity.Estado = EstadoEmergenciaInsumo.Anulado;
        var observacion = string.IsNullOrWhiteSpace(entity.Observacion)
            ? $"Anulado: {motivo}"
            : $"{entity.Observacion} | Anulado: {motivo}";
        entity.Observacion = observacion.Length > 300 ? observacion[..300] : observacion;

        await dbContext.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);

        return await ObtenerAsync(entity.Id, ct);
    }

    private async Task<Emergencia> ObtenerEmergenciaAsync(int id, CancellationToken ct) =>
        await dbContext.Set<Emergencia>().FirstOrDefaultAsync(x => x.Id == id && x.Activo, ct)
        ?? throw new NotFoundException("Emergencia", id);

    private async Task<EmergenciaInsumoResponse> ObtenerAsync(int id, CancellationToken ct) =>
        Map(await Entities.AsNoTracking().Include(x => x.Almacen).Include(x => x.Producto).Include(x => x.Dispensacion)
            .FirstAsync(x => x.Id == id, ct));

    private static EmergenciaInsumoResponse Map(EmergenciaInsumo x) => new()
    {
        Id = x.Id,
        EmergenciaId = x.EmergenciaId,
        AlmacenId = x.AlmacenId,
        AlmacenNombre = x.Almacen?.Nombre,
        ProductoId = x.ProductoId,
        ProductoNombre = x.Producto?.Nombre,
        Cantidad = x.Cantidad,
        Observacion = x.Observacion,
        Fecha = x.Fecha,
        Estado = x.Estado,
        PrecioUnitario = x.PrecioUnitario,
        Total = Math.Round(x.Cantidad * x.PrecioUnitario, 2),
        DispensacionId = x.DispensacionId,
        DispensacionNumero = x.Dispensacion?.Numero,
        DispensacionEstado = x.Dispensacion?.Estado,
        Activo = x.Activo,
        FechaCreacion = x.FechaCreacion,
        FechaModificacion = x.FechaModificacion,
        CreadoPor = x.CreadoPor,
        ModificadoPor = x.ModificadoPor
    };
}
