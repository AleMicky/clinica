export type EstadoLiquidacion = "pendiente" | "liquidada" | "anulada";

export interface LiquidacionResponse {
  id: number;
  numero: string;
  turnoCajaId: number;
  arqueoCajaId: number;
  cajaCodigo: string;
  cajaNombre: string;
  cajeroNombre: string;
  fechaHoraApertura: string;
  fechaHoraCierre?: string | null;
  fechaHora: string;
  montoArqueado: number;
  montoRecibido?: number | null;
  diferencia?: number | null;
  estado: EstadoLiquidacion;
  observacion?: string | null;
  fechaLiquidacion?: string | null;
  liquidadoPor?: string | null;
  motivoAnulacion?: string | null;
  activo: boolean;
  fechaCreacion: string;
  fechaModificacion?: string | null;
  creadoPor?: string | null;
  modificadoPor?: string | null;
}

export interface TurnoPorLiquidarResponse {
  turnoCajaId: number;
  arqueoCajaId: number;
  cajaCodigo: string;
  cajaNombre: string;
  cajeroNombre: string;
  fechaHoraApertura: string;
  fechaHoraCierre?: string | null;
  montoArqueado: number;
}

export interface CrearLiquidacionRequest {
  turnoCajaId: number;
  observacion?: string | null;
}

export interface ConfirmarLiquidacionRequest {
  montoRecibido: number;
  observacion?: string | null;
}

export interface AnularLiquidacionRequest {
  motivo: string;
}

export interface LiquidacionQueryParams {
  page?: number;
  pageSize?: number;
  search?: string;
  estado?: EstadoLiquidacion;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
}
