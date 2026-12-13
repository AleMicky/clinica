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

public sealed class DispensacionService(
    AppDbContext dbContext,
    ICorrelativoService correlativoService,
    ICobroMostradorService cobroMostradorService,
    IExistenciaMovimientoService existenciaMovimientoService,
    IMovimientoInventarioService movimientoInventarioService,
    ICurrentUserService currentUserService,
    DispensacionStock stock,
    IDispensacionConsultaService consultaService
) : IDispensacionService
{
    public async Task<DispensacionResponse> CrearAsync(
        CreateDispensacionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Detalles.Count == 0)
        {
            throw new BusinessException("Debe agregar al menos un medicamento o producto a la dispensación.");
        }

        var ownsTransaction = dbContext.Database.CurrentTransaction is null;
        await using var tx = ownsTransaction
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;
        try
        {
            var almacen = await dbContext.Almacenes
                .FirstOrDefaultAsync(x => x.Id == request.AlmacenId && x.Activo, cancellationToken);
            if (almacen is null)
            {
                throw new NotFoundException(nameof(Almacen), request.AlmacenId);
            }

            // Validar stock disponible por producto (agrupando por producto y lote) y reservar existencias
            await stock.ValidarDisponibilidadAsync(almacen, request.Detalles, cancellationToken);

            var correlativo = await correlativoService.GenerarAsync(new GenerarCorrelativoRequest
            {
                Codigo = "DISP",
                Gestion = DateTime.UtcNow.Year,
                Prefijo = "DISP",
                Longitud = 6
            }, cancellationToken);

            var clienteNombre = request.ClienteNombre?.Trim();
            if (string.IsNullOrWhiteSpace(clienteNombre) && !request.PacienteId.HasValue)
            {
                clienteNombre = "Cliente Mostrador (Venta Libre)";
            }

            var entity = new Entity.Dispensacion
            {
                Numero = correlativo.NumeroFormateado,
                Tipo = request.Tipo,
                Estado = EstadoDispensacion.PendientePago,
                Fecha = request.Fecha.HasValue ? request.Fecha.Value.ToUniversalTime() : DateTime.UtcNow,
                AlmacenId = request.AlmacenId,
                PacienteId = request.PacienteId,
                ClienteNombre = clienteNombre,
                ClienteDocumento = request.ClienteDocumento?.Trim(),
                MedicoId = request.MedicoId,
                AdmisionId = request.AdmisionId,
                Observaciones = request.Observaciones?.Trim(),
                Activo = true
            };

            // Si es hospitalaria o urgencia con admisión, puede autorizarse de inmediato con cargo a la admisión
            if (request.Tipo is TipoDispensacion.Hospitalaria or TipoDispensacion.Urgencia && request.AdmisionId.HasValue)
            {
                entity.Estado = EstadoDispensacion.Pagado;
            }

            decimal subtotal = 0m;
            decimal descuentoTotal = 0m;

            foreach (var det in request.Detalles)
            {
                subtotal += det.Cantidad * det.PrecioUnitario;
                descuentoTotal += det.Descuento;

                var detalle = await stock.ReservarLineaAsync(request.AlmacenId, det, cancellationToken);
                entity.Detalles.Add(detalle);
            }

            entity.Subtotal = subtotal;
            entity.Descuento = descuentoTotal;
            entity.Total = Math.Max(0, subtotal - descuentoTotal);

            dbContext.Set<Entity.Dispensacion>().Add(entity);
            await dbContext.SaveChangesAsync(cancellationToken);

            // Integración con Cobranza / Admisión
            if (entity.Estado == EstadoDispensacion.PendientePago && entity.Total > 0)
            {
                var numeroCobro = await cobroMostradorService.GenerarCobroPendienteAsync(
                    ComoOrigenDeCobro(entity),
                    cancellationToken);
                if (numeroCobro is not null)
                {
                    entity.ComprobanteCobro = numeroCobro;
                }
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            else if (entity.AdmisionId.HasValue && entity.Total > 0)
            {
                await cobroMostradorService.AgregarCargoEnAdmisionAsync(ComoOrigenDeCobro(entity), cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            if (tx is not null)
            {
                await tx.CommitAsync(cancellationToken);
            }

            return await consultaService.ObtenerPorIdAsync(entity.Id, cancellationToken);
        }
        catch
        {
            if (tx is not null)
            {
                await tx.RollbackAsync(cancellationToken);
            }
            throw;
        }
    }

    public async Task<DispensacionResponse> ActualizarAsync(
        int id,
        CreateDispensacionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Detalles.Count == 0)
        {
            throw new BusinessException("Debe agregar al menos un medicamento o producto a la dispensación.");
        }

        var ownsTransaction = dbContext.Database.CurrentTransaction is null;
        await using var tx = ownsTransaction
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;
        try
        {
            var entity = await dbContext.Set<Entity.Dispensacion>()
                .Include(x => x.Detalles)
                .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

            if (entity is null)
            {
                throw new NotFoundException(nameof(Entity.Dispensacion), id);
            }

            if (entity.Estado != EstadoDispensacion.PendientePago)
            {
                throw new BusinessException($"Solo se pueden modificar dispensaciones en estado Pendiente de Pago. Estado actual: '{entity.Estado}'.");
            }

            // 1. Liberar la reserva previa de existencias y lotes
            var detallesPrevios = entity.Detalles.Where(d => d.Activo).ToList();
            await stock.LiberarReservaAsync(entity.AlmacenId, detallesPrevios, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            // 2. Si cambió el almacén emisor, validar nuevo almacén
            var almacen = await dbContext.Almacenes
                .FirstOrDefaultAsync(x => x.Id == request.AlmacenId && x.Activo, cancellationToken);
            if (almacen is null)
            {
                throw new NotFoundException(nameof(Almacen), request.AlmacenId);
            }

            // 3. Validar stock disponible para los nuevos detalles
            await stock.ValidarDisponibilidadAsync(almacen, request.Detalles, cancellationToken);

            // 4. Actualizar cabecera
            var clienteNombre = request.ClienteNombre?.Trim();
            if (string.IsNullOrWhiteSpace(clienteNombre) && !request.PacienteId.HasValue)
            {
                clienteNombre = "Cliente Mostrador (Venta Libre)";
            }

            entity.Tipo = request.Tipo;
            entity.AlmacenId = request.AlmacenId;
            entity.PacienteId = request.PacienteId;
            entity.ClienteNombre = clienteNombre;
            entity.ClienteDocumento = request.ClienteDocumento?.Trim();
            entity.MedicoId = request.MedicoId;
            entity.AdmisionId = request.AdmisionId;
            entity.Observaciones = request.Observaciones?.Trim();
            if (request.Fecha.HasValue)
            {
                entity.Fecha = request.Fecha.Value.ToUniversalTime();
            }

            // 5. Eliminar detalles previos de la base de datos
            dbContext.Set<DispensacionDetalle>().RemoveRange(entity.Detalles);

            // 6. Aplicar nuevas reservas y crear nuevos detalles
            decimal subtotal = 0m;
            decimal descuentoTotal = 0m;
            var nuevosDetalles = new List<DispensacionDetalle>();

            foreach (var det in request.Detalles)
            {
                subtotal += det.Cantidad * det.PrecioUnitario;
                descuentoTotal += det.Descuento;

                var detalle = await stock.ReservarLineaAsync(request.AlmacenId, det, cancellationToken);
                detalle.DispensacionId = entity.Id;
                nuevosDetalles.Add(detalle);
            }

            entity.Subtotal = Math.Round(subtotal, 2);
            entity.Descuento = Math.Round(descuentoTotal, 2);
            entity.Total = Math.Max(0m, entity.Subtotal - entity.Descuento);
            entity.Detalles = nuevosDetalles;

            await dbContext.SaveChangesAsync(cancellationToken);
            if (tx is not null)
            {
                await tx.CommitAsync(cancellationToken);
            }

            return await consultaService.ObtenerPorIdAsync(entity.Id, cancellationToken);
        }
        catch
        {
            if (tx is not null)
            {
                await tx.RollbackAsync(cancellationToken);
            }
            throw;
        }
    }

    public async Task<DispensacionResponse> RegistrarCobroAsync(
        int id,
        RegistrarCobroDispensacionRequest request,
        CancellationToken cancellationToken = default)
    {
        var ownsTransaction = dbContext.Database.CurrentTransaction is null;
        await using var tx = ownsTransaction
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;
        try
        {
            var entity = await dbContext.Set<Entity.Dispensacion>()
                .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

            if (entity is null)
            {
                throw new NotFoundException(nameof(Entity.Dispensacion), id);
            }

            if (entity.Estado != EstadoDispensacion.PendientePago)
            {
                throw new BusinessException($"La dispensación no puede cobrarse porque está en estado {entity.Estado}.");
            }

            var metodoPagoTexto = string.IsNullOrWhiteSpace(request.MetodoPago)
                ? "Efectivo"
                : request.MetodoPago.Trim();

            var comprobante = request.ComprobanteCobro?.Trim();

            // Integrar con Cobros y MovimientosCaja del Turno de Caja activo
            var comprobanteGenerado = await cobroMostradorService.CobrarAsync(
                ComoOrigenDeCobro(entity),
                metodoPagoTexto,
                comprobante,
                cancellationToken);

            if (string.IsNullOrWhiteSpace(comprobante))
            {
                comprobante = comprobanteGenerado;
            }

            if (string.IsNullOrWhiteSpace(comprobante))
            {
                var corrRecibo = await correlativoService.GenerarAsync(new GenerarCorrelativoRequest
                {
                    Codigo = "REC",
                    Gestion = DateTime.UtcNow.Year,
                    Prefijo = "REC",
                    Longitud = 6
                }, cancellationToken);
                comprobante = corrRecibo.NumeroFormateado;
            }

            entity.Estado = EstadoDispensacion.Pagado;
            entity.FechaCobro = DateTime.UtcNow;
            entity.UsuarioCobro = currentUserService.UserName ?? currentUserService.UserId?.ToString() ?? "Caja";
            entity.MetodoPago = metodoPagoTexto;
            entity.ComprobanteCobro = comprobante;

            await dbContext.SaveChangesAsync(cancellationToken);
            if (tx is not null)
            {
                await tx.CommitAsync(cancellationToken);
            }

            return await consultaService.ObtenerPorIdAsync(entity.Id, cancellationToken);
        }
        catch
        {
            if (tx is not null)
            {
                await tx.RollbackAsync(cancellationToken);
            }
            throw;
        }
    }

    public async Task<DispensacionResponse> EntregarMedicamentosAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var ownsTransaction = dbContext.Database.CurrentTransaction is null;
        await using var tx = ownsTransaction
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;
        try
        {
            var entity = await dbContext.Set<Entity.Dispensacion>()
                .Include(x => x.Detalles)
                .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

            if (entity is null)
            {
                throw new NotFoundException(nameof(Entity.Dispensacion), id);
            }

            if (entity.Estado == EstadoDispensacion.Entregado)
            {
                throw new BusinessException("Esta dispensación ya fue entregada anteriormente.");
            }

            if (entity.Estado != EstadoDispensacion.Pagado)
            {
                throw new BusinessException("No se pueden entregar los medicamentos sin que la orden esté previamente pagada o autorizada en Cajas.");
            }

            var detallesActivos = entity.Detalles.Where(d => d.Activo).ToList();
            if (detallesActivos.Count == 0)
            {
                throw new BusinessException("La dispensación no tiene detalles activos para entregar.");
            }

            // 1. Liberar la reserva previa de existencias y lotes antes de ejecutar el movimiento de salida
            await stock.LiberarReservaAsync(entity.AlmacenId, detallesActivos, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);

            // 2. Tipo de movimiento (lo siembra TipoMovimientoInventarioSeed; el servicio informa si falta)
            var codigoTipoMov = entity.Tipo == TipoDispensacion.VentaAmbulatoria
                ? "DESPACHO_VENTA"
                : "DISPENSACION_PACIENTE";

            // 3. Generar y confirmar el Movimiento de Inventario oficial (actualiza Existencias, ExistenciasPartidas y Kárdex)
            var detallesMovimiento = detallesActivos.Select(det => new MovimientoInventarioDetalleRequest
            {
                ProductoId = det.ProductoId,
                Cantidad = det.Cantidad,
                CostoUnitario = det.PrecioUnitario,
                PartidaInventarioId = det.PartidaInventarioId
            }).ToList();

            var requestIntegracion = new MovimientoInventarioIntegracionRequest
            {
                TipoMovimiento = codigoTipoMov,
                AlmacenId = entity.AlmacenId,
                Fecha = DateTime.UtcNow,
                TipoReferencia = "DISPENSACION",
                ReferenciaId = entity.Id,
                Observacion = $"Entrega de medicamentos - Dispensación {entity.Numero} ({entity.ClienteNombre ?? "Paciente"})",
                Detalles = detallesMovimiento
            };

            var movimientoCreado = await movimientoInventarioService.CrearIntegracionAsync(
                requestIntegracion,
                confirmar: true,
                cancellationToken);

            entity.MovimientoInventarioId = movimientoCreado.Id;
            entity.Estado = EstadoDispensacion.Entregado;
            entity.FechaEntrega = DateTime.UtcNow;
            entity.UsuarioEntrega = currentUserService.UserName ?? currentUserService.UserId?.ToString() ?? "Farmacia";

            await dbContext.SaveChangesAsync(cancellationToken);
            if (tx is not null)
            {
                await tx.CommitAsync(cancellationToken);
            }

            return await consultaService.ObtenerPorIdAsync(entity.Id, cancellationToken);
        }
        catch
        {
            if (tx is not null)
            {
                await tx.RollbackAsync(cancellationToken);
            }
            throw;
        }
    }

    public async Task<DispensacionResponse> AnularAsync(
        int id,
        AnularDispensacionRequest request,
        CancellationToken cancellationToken = default)
    {
        var ownsTransaction = dbContext.Database.CurrentTransaction is null;
        await using var tx = ownsTransaction
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;
        try
        {
            var entity = await dbContext.Set<Entity.Dispensacion>()
                .Include(x => x.Detalles)
                .FirstOrDefaultAsync(x => x.Id == id && x.Activo, cancellationToken);

            if (entity is null)
            {
                throw new NotFoundException(nameof(Entity.Dispensacion), id);
            }

            if (entity.Estado == EstadoDispensacion.Anulado)
            {
                throw new BusinessException("La dispensación ya está anulada.");
            }

            var motivo = request.MotivoAnulacion.Trim();
            var detallesActivos = entity.Detalles.Where(d => d.Activo).ToList();

            if (entity.Estado == EstadoDispensacion.Entregado)
            {
                // Si ya se habían entregado los medicamentos, anular el movimiento de inventario asociado
                // o restituir existencias si no tenía MovimientoInventarioId
                if (entity.MovimientoInventarioId.HasValue)
                {
                    await movimientoInventarioService.AnularAsync(
                        entity.MovimientoInventarioId.Value,
                        new AnularMovimientoInventarioRequest
                        {
                            MotivoAnulacion = $"Anulación de dispensación {entity.Numero}: {motivo}"
                        },
                        cancellationToken);
                }
                else
                {
                    await stock.RestituirAsync(entity.AlmacenId, detallesActivos, cancellationToken);
                }
            }
            else if (entity.Estado is EstadoDispensacion.PendientePago or EstadoDispensacion.Pagado)
            {
                // Si aún no fue entregada físicamente, liberar el stock que estaba reservado
                await stock.LiberarReservaAsync(entity.AlmacenId, detallesActivos, cancellationToken);
            }

            // Revertir / Anular cobro y registrar egreso por devolución en Caja si ya se había cobrado
            await cobroMostradorService.RevertirAsync(ComoOrigenDeCobro(entity), motivo, cancellationToken);

            // Hospitalaria/Urgencia con admisión se cargan a la admisión al crearse: al anular, se retira el cargo.
            if (entity.Tipo is TipoDispensacion.Hospitalaria or TipoDispensacion.Urgencia && entity.AdmisionId.HasValue)
            {
                await cobroMostradorService.QuitarCargoEnAdmisionAsync(ComoOrigenDeCobro(entity), cancellationToken);
            }

            entity.Estado = EstadoDispensacion.Anulado;
            entity.MotivoAnulacion = motivo;

            await dbContext.SaveChangesAsync(cancellationToken);
            if (tx is not null)
            {
                await tx.CommitAsync(cancellationToken);
            }

            return await consultaService.ObtenerPorIdAsync(entity.Id, cancellationToken);
        }
        catch
        {
            if (tx is not null)
            {
                await tx.RollbackAsync(cancellationToken);
            }
            throw;
        }
    }

    private static OrigenCobroMostrador ComoOrigenDeCobro(Entity.Dispensacion entity) => new()
    {
        Numero = entity.Numero,
        Descripcion = "Dispensación",
        Etiqueta = "Farmacia",
        ConceptoIngresoCodigo = "ING-FAR",
        ConceptoIngresoNombre = "Cobro de Farmacia / Dispensación",
        ClienteNombre = entity.ClienteNombre,
        PacienteId = entity.PacienteId,
        AdmisionId = entity.AdmisionId,
        MedicoId = entity.MedicoId,
        Subtotal = entity.Subtotal,
        Descuento = entity.Descuento,
        Total = entity.Total,
        ComprobanteCobro = entity.ComprobanteCobro,
        FechaCobro = entity.FechaCobro
    };
}
