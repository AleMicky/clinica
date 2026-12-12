using Clinica.Api.Data;
using Clinica.Api.Modules.Cajas.Shared;
using Clinica.Api.Modules.Cajas.Cobro.Dtos;
using Clinica.Api.Modules.Cajas.Cobro.Enums;
using Clinica.Api.Modules.Cajas.Cobro.Mappers;
using Clinica.Api.Modules.Cajas.TurnoCaja.Dtos;
using Clinica.Api.Modules.Cajas.TurnoCaja.Entity;
using Clinica.Api.Modules.Parametros.Correlativo.Dtos;
using Clinica.Api.Modules.Parametros.Correlativo.Services;
using Clinica.Api.Modules.Ventas.Venta.Enums;
using Clinica.Api.Shared.Abstractions;
using Clinica.Api.Shared.Exceptions;
using Clinica.Api.Shared.Pagination;
using Microsoft.EntityFrameworkCore;
using System.Data;
using Clinica.Api.Modules.Notificaciones.Dtos;
using Clinica.Api.Modules.Notificaciones.Enums;
using Clinica.Api.Modules.Notificaciones.Services;
using Clinica.Api.Modules.Seguridad.Usuarios.Entity;
using CobroEntity = Clinica.Api.Modules.Cajas.Cobro.Entity.Cobro;
using MovimientoCajaEntity = Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.MovimientoCaja;
using TipoMovimientoCajaEntity = Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.TipoMovimientoCaja;
using ConceptoMovimientoCajaEntity = Clinica.Api.Modules.Cajas.MovimientoCaja.Entity.ConceptoMovimientoCaja;
using Clinica.Api.Modules.Parametros.Moneda.Entity;
using Clinica.Api.Shared.Excel;
using TurnoCajaEntity = Clinica.Api.Modules.Cajas.TurnoCaja.Entity.TurnoCaja;
using VentaPagadorEntity = Clinica.Api.Modules.Ventas.Venta.Entity.VentaPagador;

namespace Clinica.Api.Modules.Cajas.Cobro.Services;

/// <summary>Conversión de cobros a su respuesta, con la información de turno, caja, empleado y pagador.</summary>
public static class CobroResponseMapper
{
    public static CobroResponse ToResponse(
        CobroEntity entity)
    {
        return new CobroResponse
        {
            Id = entity.Id,
            Numero = entity.Numero,
            TurnoCaja = MapTurnoCajaInfo(entity.TurnoCaja),
            VentaPagador = MapVentaPagadorInfo(entity.VentaPagador),
            FechaHora = entity.FechaHora,
            Total = entity.Total,
            Estado = entity.Estado,
            Observacion = entity.Observacion,
            MotivoAnulacion = entity.MotivoAnulacion,
            FechaHoraAnulacion = entity.FechaHoraAnulacion,

            Detalles = CobroDetalleMapper.MapDetalles(entity.Detalles
                .Where(x => x.Activo)),

            Activo = entity.Activo,
            FechaCreacion = entity.FechaCreacion,
            FechaModificacion = entity.FechaModificacion,
            CreadoPor = entity.CreadoPor,
            ModificadoPor = entity.ModificadoPor
        };
    }

    public static IReadOnlyCollection<CobroResponse> ToResponseList(
            IEnumerable<CobroEntity> entities)
    {
        return entities
            .Select(ToResponse)
            .ToList();
    }

    private static TurnoCajaInfo? MapTurnoCajaInfo(
        TurnoCajaEntity? turno)
    {
        if (turno is null)
            return null;

        return new TurnoCajaInfo
        {
            Id = turno.Id,
            Caja = MapCajaInfo(turno.Caja),
            Empleado = MapEmpleadoInfo(turno.Empleado),
            FechaHoraApertura = turno.FechaHoraApertura,
            FechaHoraCierre = turno.FechaHoraCierre,
            Estado = turno.Estado
        };
    }

    private static CajaInfo? MapCajaInfo(
        Clinica.Api.Modules.Cajas.Caja.Entity.Caja? caja)
    {
        if (caja is null)
            return null;

        return new CajaInfo
        {
            Id = caja.Id,
            Codigo = caja.Codigo,
            Nombre = caja.Nombre
        };
    }

    private static EmpleadoInfo? MapEmpleadoInfo(
        Clinica.Api.Modules.RecursosHumanos.Empleado.Entity.Empleado? empleado)
    {
        if (empleado is null)
            return null;

        var nombreCompleto =
            string.Join(
                " ",
                new[]
                    {
                        empleado.Persona?.Nombres,
                        empleado.Persona?.ApellidoPaterno,
                        empleado.Persona?.ApellidoMaterno
                    }
                    .Where(x =>
                        !string.IsNullOrWhiteSpace(x)));

        return new EmpleadoInfo
        {
            Id = empleado.Id,
            CodigoEmpleado = empleado.CodigoEmpleado,
            NombreCompleto = nombreCompleto
        };
    }

    private static VentaPagadorInfo? MapVentaPagadorInfo(
        VentaPagadorEntity? pagador)
    {
        if (pagador is null)
            return null;

        var paciente = pagador.Venta?.Paciente;
        var persona = paciente?.Persona;
        var pacienteNombre =
            persona is null
                ? null
                : string.Join(
                    " ",
                    new[]
                        {
                            persona.Nombres,
                            persona.ApellidoPaterno,
                            persona.ApellidoMaterno
                        }
                        .Where(x => !string.IsNullOrWhiteSpace(x)));

        return new VentaPagadorInfo
        {
            Id = pagador.Id,
            Tipo = pagador.Tipo,
            VentaId = pagador.VentaId,
            VentaNumero = pagador.Venta?.Numero ?? string.Empty,
            VentaTotal = pagador.Venta?.Total ?? 0m,
            PacienteId = paciente?.Id,
            PacienteNombreCompleto = pacienteNombre,
            PacienteDocumento = persona?.NumeroDocumento,
            NumeroHistoriaClinica = paciente?.NumeroHistoriaClinica,
            ConvenioId = pagador.ConvenioId,
            ConvenioNombre = pagador.Convenio?.Nombre,
            Monto = pagador.Monto,
            Estado = pagador.Estado
        };
    }
}
