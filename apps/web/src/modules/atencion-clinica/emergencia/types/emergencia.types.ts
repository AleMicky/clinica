import type { PagedResult } from "../../shared/format";

export type { PagedResult };

export type EstadoEmergencia = "enEspera" | "enAtencion" | "alta" | "internado" | "derivado";

export interface EmergenciaResponse {
  id: number;
  numero: string;
  admisionId?: number | null;
  admisionNumero?: string | null;
  pacienteId: number;
  pacienteNombre: string;
  numeroHistoriaClinica: string;
  fechaHoraIngreso: string;
  motivoConsulta: string;
  estado: EstadoEmergencia;
  fechaHoraAtencion?: string | null;
  fechaHoraEgreso?: string | null;
  conducta?: string | null;
  internacionId?: number | null;
  internacionNumero?: string | null;
}

export interface RegistrarEmergenciaRequest {
  pacienteId: number;
  admisionId?: number | null;
  motivoConsulta: string;
  /** ISO 8601; si se omite, el servidor usa la hora del registro. */
  fechaHoraIngreso?: string | null;
}

export interface CerrarEmergenciaRequest {
  estado: "alta" | "internado" | "derivado";
  conducta: string;
  /** Obligatoria cuando el estado es "internado": se crea la internación en esa cama. */
  camaId?: number | null;
}

export interface EmergenciaQueryParams {
  page?: number;
  pageSize?: number;
  search?: string;
  estado?: EstadoEmergencia;
  soloActivas?: boolean;
  fechaDesde?: string;
  fechaHasta?: string;
  soloPropio?: boolean;
}

export const ESTADOS_EMERGENCIA: Record<EstadoEmergencia, string> = {
  enEspera: "En espera",
  enAtencion: "En atención",
  alta: "Alta",
  internado: "Internado",
  derivado: "Derivado",
};

export type EstadoEmergenciaInsumo = "registrado" | "anulado";
export type EstadoDispensacionInsumo = "pendientePago" | "pagado" | "entregado" | "anulado";

export const ESTADOS_DISPENSACION_INSUMO: Record<EstadoDispensacionInsumo, string> = {
  pendientePago: "Pendiente de pago",
  pagado: "Pagado",
  entregado: "Entregado",
  anulado: "Anulado",
};

export interface EmergenciaInsumoResponse {
  id: number;
  emergenciaId: number;
  almacenId: number;
  almacenNombre?: string | null;
  productoId: number;
  productoNombre?: string | null;
  cantidad: number;
  observacion?: string | null;
  fecha: string;
  estado: EstadoEmergenciaInsumo;
  precioUnitario: number;
  total: number;
  /** Dispensación de urgencia que cobra y descuenta el insumo. */
  dispensacionId?: number | null;
  dispensacionNumero?: string | null;
  dispensacionEstado?: EstadoDispensacionInsumo | null;
  fechaCreacion?: string | null;
  creadoPor?: string | null;
}

export interface RegistrarEmergenciaInsumoRequest {
  almacenId: number;
  productoId: number;
  cantidad: number;
  observacion?: string | null;
}

export interface RegistrarEmergenciaInsumosLoteRequest {
  insumos: RegistrarEmergenciaInsumoRequest[];
}

export interface AnularEmergenciaInsumoRequest {
  motivoAnulacion: string;
}

export type EstadoEmergenciaServicio = "registrado" | "anulado";

export interface EmergenciaServicioResponse {
  id: number;
  emergenciaId: number;
  servicioId: number;
  servicioCodigo?: string | null;
  servicioNombre?: string | null;
  medicoId?: number | null;
  medicoNombre?: string | null;
  cantidad: number;
  precioUnitario: number;
  descuento: number;
  total: number;
  observacion?: string | null;
  fecha: string;
  estado: EstadoEmergenciaServicio;
}

export interface RegistrarEmergenciaServicioRequest {
  servicioId: number;
  medicoId?: number | null;
  cantidad: number;
  precioUnitario: number;
  descuento?: number;
  observacion?: string | null;
}

export interface RegistrarEmergenciaServiciosLoteRequest {
  servicios: RegistrarEmergenciaServicioRequest[];
}

export interface AnularEmergenciaServicioRequest {
  motivoAnulacion: string;
}

export type TipoLineaCuenta = "servicio" | "insumo";

export interface CuentaLineaResponse {
  tipo: TipoLineaCuenta;
  id: number;
  descripcion: string;
  /** Médico (servicios) o almacén (insumos). */
  referencia?: string | null;
  cantidad: number;
  precioUnitario: number;
  descuento: number;
  total: number;
  fecha: string;
}

export type EstadoAdmisionCuenta = "registrada" | "confirmada" | "enviadaVenta" | "cancelada";
export type EstadoVentaCuenta = "pendiente" | "pendienteCobro" | "parcialmentePagada" | "pagada" | "anulada";

export const ESTADOS_VENTA_CUENTA: Record<EstadoVentaCuenta, string> = {
  pendiente: "Pendiente",
  pendienteCobro: "Pendiente de cobro",
  parcialmentePagada: "Parcialmente pagada",
  pagada: "Pagada",
  anulada: "Anulada",
};

/** Detalle de lo consumido en la emergencia y estado de su cobro. */
export interface EmergenciaCuentaResponse {
  emergenciaId: number;
  numero: string;
  pacienteNombre: string;
  numeroHistoriaClinica: string;
  estado: EstadoEmergencia;
  fechaHoraIngreso: string;
  fechaHoraEgreso?: string | null;
  admisionId?: number | null;
  admisionNumero?: string | null;
  admisionEstado?: EstadoAdmisionCuenta | null;
  lineas: CuentaLineaResponse[];
  totalServicios: number;
  totalInsumos: number;
  total: number;
  /** Internación que continúa esta cuenta cuando el paciente pasó a internación. */
  internacionId?: number | null;
  internacionNumero?: string | null;
  internacionActiva: boolean;
  /** Otros cargos de la misma admisión (p. ej. durante la internación); no incluidos en `total`. */
  otrosCargos: number;
  /** Venta generada al dar el alta: se cobra en Caja. */
  ventaId?: number | null;
  ventaNumero?: string | null;
  ventaEstado?: EstadoVentaCuenta | null;
}

/**
 * Lo mínimo para operar la cuenta de una emergencia desde cualquier pantalla (cola de emergencias o
 * internación): `admiteCargos` es falso cuando la emergencia está cerrada y no continúa en una internación activa.
 */
export interface CuentaEmergenciaRef {
  id: number;
  numero: string;
  pacienteNombre: string;
  admiteCargos: boolean;
}
