using Clinica.Api.Data;
using MovimientoCajaEntity = Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.MovimientoCaja;
using CobroEntity = Clinica.Api.Modules.Cajas.Cobro.Entity.Cobro;
using TurnoCajaEntity = Clinica.Api.Modules.Cajas.TurnoCaja.Entity.TurnoCaja;
using Clinica.Api.Modules.Cajas.Cobro.Entity;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.CobroMostrador.Dtos;
using Clinica.Api.Modules.Cajas.MovimientoCaja.Entity;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Modules.Parametros.MetodoPago.Entity;
using Clinica.Api.Modules.Parametros.Moneda.Entity;
using Clinica.Api.Modules.Recepcion.Admision.Entity;
using Clinica.Api.Modules.Recepcion.Admision.Enums;
using Clinica.Api.Modules.Recepcion.Pacientes.Entity;
using Clinica.Api.Modules.Seguridad.Personas.Entity;
using Clinica.Api.Modules.Servicios.CategoriaServicio.Entity;
using Clinica.Api.Modules.Servicios.Servicios.Entity;
using Clinica.Api.Modules.Ventas.Venta.Entity;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Shared.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Clinica.Api.Modules.Cajas.CobroMostrador.Services;

public interface ICobroMostradorService
{
    /// <summary>
    /// Crea la venta, el pagador y un cobro pendiente en el turno de caja abierto.
    /// Devuelve el número del cobro, o null si no hay un turno abierto.
    /// </summary>
    Task<string?> GenerarCobroPendienteAsync(
        OrigenCobroMostrador origen,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Confirma el cobro del documento de origen (creándolo si hace falta) y registra el ingreso en caja.
    /// Devuelve el comprobante, o el comprobante manual si no hay un turno abierto.
    /// </summary>
    Task<string?> CobrarAsync(
        OrigenCobroMostrador origen,
        string metodoPagoNombre,
        string? comprobanteManual,
        CancellationToken cancellationToken = default);

    /// <summary>Anula el cobro del documento de origen y registra el egreso si ya se había cobrado.</summary>
    Task RevertirAsync(
        OrigenCobroMostrador origen,
        string motivoAnulacion,
        CancellationToken cancellationToken = default);

    /// <summary>Agrega el cargo del documento de origen al detalle de su admisión hospitalaria.</summary>
    Task AgregarCargoEnAdmisionAsync(
        OrigenCobroMostrador origen,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Integración de cobros de venta de mostrador originados en otros módulos (hoy, Farmacia).
/// Concentra las escrituras sobre Ventas, Cobros y Movimientos de caja para que el módulo de origen
/// no tenga que conocer esas tablas.
/// </summary>
public sealed class CobroMostradorService(
    AppDbContext dbContext,
    ICorrelativoService correlativoService,
    ICurrentUserService currentUserService
) : ICobroMostradorService
{
    public async Task<string?> GenerarCobroPendienteAsync(
        OrigenCobroMostrador origen,
        CancellationToken cancellationToken = default)
    {
        var cobro = await CrearCobroPendienteAsync(origen, cancellationToken);
        return cobro?.Numero;
    }


    private async Task<TurnoCajaEntity?> ObtenerTurnoCajaAbiertoAsync(CancellationToken cancellationToken)
    {
        var userId = currentUserService.UserId;
        if (userId.HasValue)
        {
            var empleadoId = await dbContext.Users
                .Where(u => u.Id == userId.Value)
                .Join(
                    dbContext.Empleados,
                    u => u.PersonaId,
                    e => e.PersonaId,
                    (_, e) => e.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (empleadoId > 0)
            {
                var turnoUsuario = await dbContext.TurnosCaja
                    .Include(t => t.Empleado)
                    .FirstOrDefaultAsync(
                        t => t.EmpleadoId == empleadoId &&
                             t.Estado == EstadoTurnoCaja.Abierto &&
                             t.Activo,
                        cancellationToken);

                if (turnoUsuario != null)
                {
                    return turnoUsuario;
                }
            }
        }

        // Si el usuario actual no tiene turno propio (ej. Farmacia / Admin), usar el turno de caja abierto activo
        return await dbContext.TurnosCaja
            .Include(t => t.Empleado)
            .Where(t => t.Estado == EstadoTurnoCaja.Abierto && t.Activo)
            .OrderByDescending(t => t.FechaHoraApertura)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<CobroEntity?> CrearCobroPendienteAsync(
        OrigenCobroMostrador origen,
        CancellationToken cancellationToken)
    {
        var turnoCaja = await ObtenerTurnoCajaAbiertoAsync(cancellationToken);
        if (turnoCaja is null)
        {
            return null;
        }

        var monedaBase = await AsegurarMonedaBaseAsync(cancellationToken);
        var servicioFarmacia = await AsegurarServicioFarmaciaAsync(cancellationToken);
        var pacienteId = await ResolverPacienteParaVentaAsync(origen, cancellationToken);
        var admisionId = await ResolverAdmisionParaVentaAsync(origen, pacienteId, turnoCaja.EmpleadoId, servicioFarmacia.Id, cancellationToken);

        var corrVenta = await correlativoService.GenerarAsync(new GenerarCorrelativoRequest
        {
            Codigo = "VTA",
            Gestion = DateTime.UtcNow.Year,
            Prefijo = "VTA",
            Longitud = 6
        }, cancellationToken);

        var venta = new Venta
        {
            Numero = corrVenta.NumeroFormateado,
            AdmisionId = admisionId,
            PacienteId = pacienteId,
            VendedorId = turnoCaja.EmpleadoId,
            MonedaId = monedaBase.Id,
            Fecha = DateTime.UtcNow,
            Subtotal = origen.Subtotal,
            Descuento = origen.Descuento,
            Total = origen.Total,
            Estado = EstadoVenta.PendienteCobro,
            Activo = true
        };

        venta.Detalles.Add(new VentaDetalle
        {
            ServicioId = servicioFarmacia.Id,
            MedicoId = origen.MedicoId,
            Cantidad = 1m,
            PrecioUnitario = origen.Subtotal,
            Descuento = origen.Descuento,
            Total = origen.Total,
            MontoMedico = 0m,
            MontoClinica = origen.Total,
            Activo = true
        });

        var ventaPagador = new VentaPagador
        {
            Tipo = TipoPagador.Paciente,
            Monto = origen.Total,
            Estado = EstadoVentaPagador.Pendiente,
            Activo = true
        };
        venta.Pagadores.Add(ventaPagador);

        dbContext.Ventas.Add(venta);
        await dbContext.SaveChangesAsync(cancellationToken);

        var corrCobro = await correlativoService.GenerarAsync(new GenerarCorrelativoRequest
        {
            Codigo = "COB",
            Gestion = DateTime.UtcNow.Year,
            Prefijo = "COB",
            Longitud = 6
        }, cancellationToken);

        var cobro = new CobroEntity
        {
            Numero = corrCobro.NumeroFormateado,
            TurnoCajaId = turnoCaja.Id,
            VentaPagadorId = ventaPagador.Id,
            FechaHora = DateTime.UtcNow,
            Total = 0m,
            Estado = EstadoCobro.Registrado,
            Observacion = $"{origen.Descripcion} {origen.Etiqueta} {origen.Numero} - {origen.ClienteNombre ?? "Paciente"}",
            Activo = true
        };

        dbContext.Cobros.Add(cobro);
        await dbContext.SaveChangesAsync(cancellationToken);

        return cobro;
    }

    public async Task<string?> CobrarAsync(
        OrigenCobroMostrador origen,
        string metodoPagoNombre,
        string? comprobanteManual,
        CancellationToken cancellationToken)
    {
        var turnoCaja = await ObtenerTurnoCajaAbiertoAsync(cancellationToken);
        if (turnoCaja is null)
        {
            return comprobanteManual;
        }

        var monedaBase = await AsegurarMonedaBaseAsync(cancellationToken);
        var metodoPago = await ResolverMetodoPagoAsync(metodoPagoNombre, cancellationToken);

        // Buscar si ya tenía un Cobro pendiente creado al registrar el documento de origen
        var cobro = await dbContext.Cobros
            .Include(c => c.VentaPagador)
                .ThenInclude(vp => vp.Venta)
            .Include(c => c.Detalles)
            .FirstOrDefaultAsync(
                c => c.Activo &&
                     ((origen.ComprobanteCobro != null && c.Numero == origen.ComprobanteCobro) ||
                      (c.Observacion != null && c.Observacion.Contains(origen.Numero))),
                cancellationToken);

        if (cobro is null)
        {
            cobro = await CrearCobroPendienteAsync(origen, cancellationToken);
            if (cobro != null)
            {
                await dbContext.Entry(cobro).Reference(c => c.VentaPagador).LoadAsync(cancellationToken);
                if (cobro.VentaPagador != null)
                {
                    await dbContext.Entry(cobro.VentaPagador).Reference(vp => vp.Venta).LoadAsync(cancellationToken);
                }
            }
        }

        var referencia = !string.IsNullOrWhiteSpace(comprobanteManual)
            ? comprobanteManual
            : (cobro?.Numero ?? origen.Numero);

        if (cobro != null && cobro.Estado == EstadoCobro.Registrado)
        {
            cobro.TurnoCajaId = turnoCaja.Id;
            cobro.FechaHora = DateTime.UtcNow;
            cobro.Total = origen.Total;
            cobro.Estado = EstadoCobro.Confirmado;
            cobro.Observacion = $"Cobro {origen.Etiqueta} {origen.Numero} ({metodoPagoNombre})";

            cobro.Detalles.Add(new CobroDetalle
            {
                CobroId = cobro.Id,
                MetodoPagoId = metodoPago.Id,
                MonedaId = monedaBase.Id,
                Monto = origen.Total,
                TipoCambio = 1m,
                MontoMonedaBase = origen.Total,
                Referencia = referencia,
                Observacion = $"{origen.Descripcion} {origen.Numero}",
                Activo = true
            });

            if (cobro.VentaPagador != null)
            {
                cobro.VentaPagador.Estado = EstadoVentaPagador.Pagado;
                if (cobro.VentaPagador.Venta != null)
                {
                    cobro.VentaPagador.Venta.Estado = EstadoVenta.Pagada;
                }
            }
        }

        // Registrar Movimiento de Caja (Ingreso por Farmacia)
        var (tipoIngreso, conceptoFarmacia) = await AsegurarConceptoCajaAsync(
            tipoCodigo: "ING",
            tipoNombre: "Ingreso a Caja",
            naturaleza: "ENTRADA",
            conceptoCodigo: origen.ConceptoIngresoCodigo,
            conceptoNombre: origen.ConceptoIngresoNombre,
            cancellationToken);

        dbContext.MovimientosCaja.Add(new MovimientoCajaEntity
        {
            TurnoCajaId = turnoCaja.Id,
            TipoMovimientoCajaId = tipoIngreso.Id,
            ConceptoMovimientoCajaId = conceptoFarmacia.Id,
            MonedaId = monedaBase.Id,
            FechaHora = DateTime.UtcNow,
            Monto = origen.Total,
            TipoCambio = 1m,
            MontoMonedaBase = origen.Total,
            NaturalezaAplicada = "ENTRADA",
            Referencia = referencia,
            Observacion = $"Cobro de {origen.Descripcion.ToLowerInvariant()} {origen.Numero} ({metodoPagoNombre}) - {origen.ClienteNombre ?? "Paciente"}",
            Activo = true
        });

        return cobro?.Numero ?? referencia;
    }

    public async Task RevertirAsync(
        OrigenCobroMostrador origen,
        string motivoAnulacion,
        CancellationToken cancellationToken)
    {
        var cobro = await dbContext.Cobros
            .Include(c => c.VentaPagador)
                .ThenInclude(vp => vp.Venta)
            .FirstOrDefaultAsync(
                c => c.Activo &&
                     c.Estado != EstadoCobro.Anulado &&
                     ((origen.ComprobanteCobro != null && c.Numero == origen.ComprobanteCobro) ||
                      (c.Observacion != null && c.Observacion.Contains(origen.Numero))),
                cancellationToken);

        if (cobro != null)
        {
            cobro.Estado = EstadoCobro.Anulado;
            cobro.MotivoAnulacion = $"Anulación de {origen.Descripcion.ToLowerInvariant()} {origen.Numero}: {motivoAnulacion}";
            cobro.FechaHoraAnulacion = DateTime.UtcNow;

            if (cobro.VentaPagador != null)
            {
                cobro.VentaPagador.Estado = EstadoVentaPagador.Anulado;
                if (cobro.VentaPagador.Venta != null)
                {
                    cobro.VentaPagador.Venta.Estado = EstadoVenta.Anulada;
                }
            }
        }

        // Si ya se había cobrado dinero, registrar el egreso por devolución/anulación en el turno activo
        if (origen.FechaCobro.HasValue && origen.Total > 0)
        {
            var turnoCaja = await ObtenerTurnoCajaAbiertoAsync(cancellationToken);
            if (turnoCaja != null)
            {
                var monedaBase = await AsegurarMonedaBaseAsync(cancellationToken);
                var (tipoEgreso, conceptoDevolucion) = await AsegurarConceptoCajaAsync(
                    tipoCodigo: "EGR",
                    tipoNombre: "Egreso de Caja",
                    naturaleza: "SALIDA",
                    conceptoCodigo: "EGR-DEV",
                    conceptoNombre: "Devolución / Reembolso",
                    cancellationToken);

                dbContext.MovimientosCaja.Add(new MovimientoCajaEntity
                {
                    TurnoCajaId = turnoCaja.Id,
                    TipoMovimientoCajaId = tipoEgreso.Id,
                    ConceptoMovimientoCajaId = conceptoDevolucion.Id,
                    MonedaId = monedaBase.Id,
                    FechaHora = DateTime.UtcNow,
                    Monto = origen.Total,
                    TipoCambio = 1m,
                    MontoMonedaBase = origen.Total,
                    NaturalezaAplicada = "SALIDA",
                    Referencia = origen.ComprobanteCobro ?? origen.Numero,
                    Observacion = $"Anulación de {origen.Descripcion.ToLowerInvariant()} {origen.Numero}: {motivoAnulacion}",
                    Activo = true
                });
            }
        }
    }

    public async Task AgregarCargoEnAdmisionAsync(
        OrigenCobroMostrador origen,
        CancellationToken cancellationToken)
    {
        if (!origen.AdmisionId.HasValue) return;

        var admision = await dbContext.Admisiones
            .Include(a => a.Detalles)
            .FirstOrDefaultAsync(a => a.Id == origen.AdmisionId.Value && a.Activo, cancellationToken);

        if (admision is null || admision.Estado == EstadoAdmision.Cancelada) return;

        var servicioFarmacia = await AsegurarServicioFarmaciaAsync(cancellationToken);

        admision.Detalles.Add(new AdmisionDetalle
        {
            AdmisionId = admision.Id,
            ServicioId = servicioFarmacia.Id,
            MedicoId = origen.MedicoId,
            Cantidad = 1m,
            PrecioUnitario = origen.Subtotal,
            Descuento = origen.Descuento,
            Total = origen.Total,
            Activo = true
        });
    }

    private async Task<Moneda> AsegurarMonedaBaseAsync(CancellationToken cancellationToken)
    {
        var moneda = await dbContext.Monedas
            .FirstOrDefaultAsync(m => m.EsBase && m.Activo, cancellationToken)
            ?? await dbContext.Monedas.FirstOrDefaultAsync(m => m.Activo, cancellationToken);

        if (moneda != null) return moneda;

        moneda = new Moneda
        {
            Codigo = "BOB",
            Nombre = "Boliviano",
            Simbolo = "Bs.",
            EsBase = true,
            Activo = true,
            FechaCreacion = DateTime.UtcNow
        };
        dbContext.Monedas.Add(moneda);
        await dbContext.SaveChangesAsync(cancellationToken);
        return moneda;
    }

    private async Task<MetodoPago> ResolverMetodoPagoAsync(
        string metodoPagoNombre,
        CancellationToken cancellationToken)
    {
        var upper = metodoPagoNombre.Trim().ToUpperInvariant();

        // 1. Buscar coincidencia exacta por nombre o código
        var metodoExacto = await dbContext.MetodosPago
            .FirstOrDefaultAsync(
                m => m.Activo &&
                     (m.Nombre.ToUpper() == upper || m.Codigo.ToUpper() == upper),
                cancellationToken);

        if (metodoExacto != null) return metodoExacto;

        // 2. Buscar por código normalizado o coincidencia parcial
        var codigoBuscado = upper switch
        {
            var s when s.Contains("EFECTIVO") => "EFECTIVO",
            var s when s.Contains("TARJETA") => "TARJETA",
            var s when s.Contains("QR") => "QR",
            var s when s.Contains("TRANSFERENCIA") => "TRANSFERENCIA",
            _ => upper
        };

        var metodo = await dbContext.MetodosPago
            .FirstOrDefaultAsync(
                m => m.Activo &&
                     (m.Codigo.ToUpper() == codigoBuscado ||
                      m.Nombre.ToUpper().Contains(upper)),
                cancellationToken)
            ?? await dbContext.MetodosPago.FirstOrDefaultAsync(m => m.Activo, cancellationToken);

        if (metodo != null) return metodo;

        metodo = new MetodoPago
        {
            Codigo = "EFECTIVO",
            Nombre = "Efectivo",
            RequiereReferencia = false,
            Activo = true,
            FechaCreacion = DateTime.UtcNow
        };
        dbContext.MetodosPago.Add(metodo);
        await dbContext.SaveChangesAsync(cancellationToken);
        return metodo;
    }

    private async Task<(TipoMovimientoCaja Tipo, ConceptoMovimientoCaja Concepto)> AsegurarConceptoCajaAsync(
        string tipoCodigo,
        string tipoNombre,
        string naturaleza,
        string conceptoCodigo,
        string conceptoNombre,
        CancellationToken cancellationToken)
    {
        var tipo = await dbContext.TiposMovimientoCaja
            .FirstOrDefaultAsync(t => t.Codigo == tipoCodigo && t.Activo, cancellationToken);

        if (tipo is null)
        {
            tipo = new TipoMovimientoCaja
            {
                Codigo = tipoCodigo,
                Nombre = tipoNombre,
                Descripcion = tipoNombre,
                Naturaleza = naturaleza,
                Activo = true,
                FechaCreacion = DateTime.UtcNow
            };
            dbContext.TiposMovimientoCaja.Add(tipo);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var concepto = await dbContext.ConceptosMovimientoCaja
            .FirstOrDefaultAsync(
                c => c.TipoMovimientoCajaId == tipo.Id &&
                     c.Codigo == conceptoCodigo &&
                     c.Activo,
                cancellationToken);

        if (concepto is null)
        {
            concepto = new ConceptoMovimientoCaja
            {
                TipoMovimientoCajaId = tipo.Id,
                Codigo = conceptoCodigo,
                Nombre = conceptoNombre,
                Descripcion = conceptoNombre,
                Activo = true,
                FechaCreacion = DateTime.UtcNow
            };
            dbContext.ConceptosMovimientoCaja.Add(concepto);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return (tipo, concepto);
    }

    private async Task<Servicio> AsegurarServicioFarmaciaAsync(CancellationToken cancellationToken)
    {
        var servicio = await dbContext.Servicio
            .FirstOrDefaultAsync(
                s => s.Activo && (s.Codigo == "FAR-DISP" || s.Codigo == "HOS-159"),
                cancellationToken);

        if (servicio != null) return servicio;

        var categoria = await dbContext.CategoriaServicio
            .FirstOrDefaultAsync(c => c.Codigo == "FAR" && c.Activo, cancellationToken);

        if (categoria is null)
        {
            categoria = new CategoriaServicio
            {
                Codigo = "FAR",
                Nombre = "FARMACIA Y MEDICAMENTOS",
                Descripcion = "Dispensación y venta de medicamentos en farmacia",
                Activo = true,
                FechaCreacion = DateTime.UtcNow
            };
            dbContext.CategoriaServicio.Add(categoria);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        servicio = new Servicio
        {
            CategoriaServicioId = categoria.Id,
            Codigo = "FAR-DISP",
            Nombre = "Dispensación de Medicamentos (Farmacia)",
            Descripcion = "Cargo por dispensación de medicamentos e insumos farmacéuticos",
            Activo = true,
            FechaCreacion = DateTime.UtcNow
        };
        dbContext.Servicio.Add(servicio);
        await dbContext.SaveChangesAsync(cancellationToken);
        return servicio;
    }

    private async Task<int> ResolverPacienteParaVentaAsync(
        OrigenCobroMostrador origen,
        CancellationToken cancellationToken)
    {
        if (origen.PacienteId.HasValue)
        {
            return origen.PacienteId.Value;
        }

        var pacienteMostrador = await dbContext.Pacientes
            .FirstOrDefaultAsync(
                p => p.NumeroHistoriaClinica == "HC-FARM-MOSTRADOR" && p.Activo,
                cancellationToken);

        if (pacienteMostrador != null)
        {
            return pacienteMostrador.Id;
        }

        var personaMostrador = await dbContext.Personas
            .FirstOrDefaultAsync(
                p => p.TipoDocumento == "CI" && p.NumeroDocumento == "99999999" && p.ComplementoDocumento == null,
                cancellationToken);

        if (personaMostrador is null)
        {
            personaMostrador = new Persona
            {
                Nombres = "Cliente Mostrador",
                ApellidoPaterno = "Farmacia",
                ApellidoMaterno = null,
                FechaNacimiento = new DateOnly(1990, 1, 1),
                TipoDocumento = "CI",
                NumeroDocumento = "99999999",
                Genero = "Otro",
                Activo = true,
                FechaCreacion = DateTime.UtcNow
            };
            dbContext.Personas.Add(personaMostrador);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        pacienteMostrador = new Paciente
        {
            PersonaId = personaMostrador.Id,
            NumeroHistoriaClinica = "HC-FARM-MOSTRADOR",
            Activo = true,
            FechaCreacion = DateTime.UtcNow
        };
        dbContext.Pacientes.Add(pacienteMostrador);
        await dbContext.SaveChangesAsync(cancellationToken);

        return pacienteMostrador.Id;
    }

    private async Task<int> ResolverAdmisionParaVentaAsync(
        OrigenCobroMostrador origen,
        int pacienteId,
        int recepcionistaId,
        int servicioId,
        CancellationToken cancellationToken)
    {
        if (origen.AdmisionId.HasValue)
        {
            return origen.AdmisionId.Value;
        }

        var admisionExistente = await dbContext.Admisiones
            .Where(a => a.PacienteId == pacienteId && a.Activo && a.Estado != EstadoAdmision.Cancelada)
            .OrderByDescending(a => a.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (admisionExistente != null)
        {
            return admisionExistente.Id;
        }

        var corrAdm = await correlativoService.GenerarAsync(new GenerarCorrelativoRequest
        {
            Codigo = "ADM",
            Gestion = DateTime.UtcNow.Year,
            Prefijo = "ADM",
            Longitud = 6
        }, cancellationToken);

        var nuevaAdmision = new Admision
        {
            Numero = corrAdm.NumeroFormateado,
            PacienteId = pacienteId,
            RecepcionistaId = recepcionistaId,
            FechaHora = DateTime.UtcNow,
            Estado = EstadoAdmision.EnviadaVenta,
            Observacion = $"Admisión automática {origen.Etiqueta} ({origen.Numero})",
            Activo = true,
            Detalles =
            [
                new AdmisionDetalle
                {
                    ServicioId = servicioId,
                    MedicoId = origen.MedicoId,
                    Cantidad = 1m,
                    PrecioUnitario = origen.Subtotal,
                    Descuento = origen.Descuento,
                    Total = origen.Total,
                    Activo = true
                }
            ]
        };

        dbContext.Admisiones.Add(nuevaAdmision);
        await dbContext.SaveChangesAsync(cancellationToken);
        return nuevaAdmision.Id;
    }
}
