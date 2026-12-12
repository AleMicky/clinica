export enum EstadoVenta {
  Pendiente = 1,
  PendienteCobro = 2,
  ParcialmentePagada = 3,
  Pagada = 4,
  Anulada = 5,
}

export const EstadoVentaLabels: Record<EstadoVenta, string> = {
  [EstadoVenta.Pendiente]: "Pendiente",
  [EstadoVenta.PendienteCobro]: "Pendiente de Cobro",
  [EstadoVenta.ParcialmentePagada]: "Parcialmente Pagada",
  [EstadoVenta.Pagada]: "Pagada",
  [EstadoVenta.Anulada]: "Anulada",
};

export enum TipoPagador {
  Paciente = 1,
  Convenio = 2,
}

export enum EstadoVentaPagador {
  Pendiente = 1,
  ParcialmentePagado = 2,
  Pagado = 3,
  Anulado = 4,
}

export interface AuditableResponse {
  fechaCreacion?: string;
  creadoPor?: string;
  lastModifiedAt?: string;
  lastModifiedBy?: string;
}

export interface PacienteBaseInfo {
  id: number;
  numeroHistoriaClinica: string;
  nombreCompleto: string;
}

export interface EmpleadoBaseInfo {
  id: number;
  codigoEmpleado?: string | null;
  nombreCompleto: string;
}

export interface MonedaInfo {
  id: number;
  codigo: string;
  nombre: string;
  simbolo?: string;
}

export interface ServiceInfo {
  id: number;
  codigo: string;
  nombre: string;
}

export interface MedicoInfo {
  id: number;
  nombreMedico: string;
}

export interface VentaDetalleResponse extends AuditableResponse {
  id: number;
  ventaId: number;
  servicioId?: number;
  servicio?: ServiceInfo | null;
  medicoId?: number | null;
  medico?: MedicoInfo | null;
  cantidad: number;
  precioUnitario: number;
  descuento: number;
  total: number;
  montoMedico?: number | null;
  montoClinica?: number | null;
}

export interface VentaPagadorResponse extends AuditableResponse {
  id: number;
  ventaId: number;
  tipo: TipoPagador;
  convenioId?: number | null;
  monto: number;
  estado: EstadoVentaPagador;
}

export interface VentaResponse extends AuditableResponse {
  id: number;
  numero: string;
  admisionId: number;
  paciente?: PacienteBaseInfo | null;
  vendedor?: EmpleadoBaseInfo | null;
  moneda?: MonedaInfo | null;
  fecha: string;
  subtotal: number;
  descuento: number;
  total: number;
  estado: EstadoVenta;
  detalles: VentaDetalleResponse[];
  pagadores: VentaPagadorResponse[];
}

export interface VentaDetalleRequest {
  servicioId: number;
  medicoId?: number | null;
  cantidad: number;
  precioUnitario: number;
  descuento: number;
}

export type CreateVentaDetalleRequest = VentaDetalleRequest;
export type UpdateVentaDetalleRequest = VentaDetalleRequest;

export interface VentaPagadorRequest {
  tipo: TipoPagador;
  convenioId?: number | null;
  monto: number;
}

export type CreateVentaPagadorRequest = VentaPagadorRequest;
export type UpdateVentaPagadorRequest = VentaPagadorRequest;

export interface VentaRequest {
  admisionId: number;
  pacienteId: number;
  vendedorId: number;
  monedaId: number;
  fecha: string;
  detalles: VentaDetalleRequest[];
  pagadores: VentaPagadorRequest[];
}

export type CreateVentaRequest = VentaRequest;
export type UpdateVentaRequest = VentaRequest;

export interface CambiarEstadoVentaRequest {
  estadoDestino: EstadoVenta;
  motivo?: string;
  cajaId?: number;
}

export interface VentaQueryParams {
  pageNumber?: number;
  pageSize?: number;
  search?: string;
  estado?: EstadoVenta;
  fechaDesde?: string;
  fechaHasta?: string;
}

export interface ExportarVentasQueryParams {
  search?: string;
  estado?: EstadoVenta;
  fechaDesde?: string;
  fechaHasta?: string;
}

export interface PagedResult<T> {
  items: T[];
  totalItems: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
}

export interface VentaMetricsQueryParams {
  search?: string;
  fechaDesde?: string;
  fechaHasta?: string;
}

export interface VentaDiaria {
  fecha: string;
  monto: number;
  cantidad: number;
}

export interface TopServicio {
  servicioId: number;
  nombre: string;
  cantidad: number;
  total: number;
}

export interface TopVendedor {
  vendedorId: number;
  nombre: string;
  cantidadVentas: number;
  totalVendido: number;
}

export interface VentaMetrics {
  totalVentas: number;
  pendientes: number;
  pendientesCobro: number;
  pagadas: number;
  anuladas: number;
  montoTotal: number;
  montoCobrado: number;
  montoPorCobrar: number;
  subtotalBruto: number;
  totalDescuentos: number;
  ticketPromedio: number;
  tendenciaDiaria?: VentaDiaria[];
  topServicios?: TopServicio[];
  topVendedores?: TopVendedor[];
}

// Helpers de formateo limpio
export function formatVentaServicioNombre(detalle: VentaDetalleResponse): string {
  if (detalle.servicio?.nombre) {
    return detalle.servicio.nombre;
  }
  return `Servicio #${detalle.servicioId || detalle.servicio?.id || detalle.id}`;
}

export function formatVentaMedicoNombre(detalle: VentaDetalleResponse): string {
  if (detalle.medico?.nombreMedico) {
    return detalle.medico.nombreMedico;
  }
  return detalle.medicoId ? `Médico #${detalle.medicoId}` : "Sin asignar";
}
