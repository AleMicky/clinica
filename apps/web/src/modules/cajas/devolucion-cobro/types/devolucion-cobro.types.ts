import type { EstadoCobro } from "../../cobro/types/cobro.types";

export interface DevolucionCobroResponse {
  id: number;
  numero: string;
  cobro?: {
    id: number;
    numero: string;
    fechaHora: string;
    total: number;
    estado: EstadoCobro;
  } | null;
  turnoCaja?: { id: number } | null;
  metodoPago?: { id: number; codigo: string; nombre: string } | null;
  moneda?: { id: number; codigo: string; nombre: string; simbolo?: string | null } | null;
  fechaHora: string;
  monto: number;
  tipoCambio: number;
  montoMonedaBase: number;
  motivo: string;
  motivoAnulacion?: string | null;
  fechaHoraAnulacion?: string | null;
  activo: boolean;
  fechaCreacion?: string;
}

/** El turno, la fecha y el tipo de cambio los fija el servidor. */
export interface CreateDevolucionCobroRequest {
  cobroId: number;
  metodoPagoId: number;
  monedaId: number;
  monto: number;
  motivo: string;
}

export interface AnularDevolucionCobroRequest {
  motivo: string;
}

export interface DevolucionCobroQueryParams {
  page?: number;
  pageSize?: number;
  search?: string;
  cobroId?: number;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
}
