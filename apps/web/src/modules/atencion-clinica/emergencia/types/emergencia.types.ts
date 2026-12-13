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
  /** Importe de insumos usados que todavía no se pagó en Caja. */
  insumosPendientesCobro?: number;
  internacionId?: number | null;
  internacionNumero?: string | null;
}

export interface RegistrarEmergenciaRequest {
  pacienteId: number;
  admisionId?: number | null;
  motivoConsulta: string;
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
}

export const ESTADOS_EMERGENCIA: Record<EstadoEmergencia, string> = {
  enEspera: "En espera",
  enAtencion: "En atención",
  alta: "Alta",
  internado: "Internado",
  derivado: "Derivado",
};
