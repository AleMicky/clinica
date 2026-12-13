import type { PagedResult } from "../../shared/format";

export type { PagedResult };

export type EstadoCama = "disponible" | "ocupada" | "mantenimiento";
export type EstadoInternacion = "activa" | "alta";

export interface CamaResponse {
  id: number;
  codigo: string;
  ubicacion?: string | null;
  estado: EstadoCama;
}

export interface CamaRequest {
  codigo: string;
  ubicacion?: string | null;
  estado: EstadoCama;
}

export interface NotaEnfermeriaResponse {
  id: number;
  fechaHora: string;
  nota: string;
  temperatura?: number | null;
  frecuenciaCardiaca?: number | null;
  frecuenciaRespiratoria?: number | null;
  presionSistolica?: number | null;
  presionDiastolica?: number | null;
  saturacionOxigeno?: number | null;
  creadoPor?: string | null;
}

export interface InternacionResponse {
  id: number;
  numero: string;
  emergenciaId?: number | null;
  /** Importe de insumos usados que todavía no se pagó en Caja. */
  insumosPendientesCobro?: number;
  admisionId?: number | null;
  admisionNumero?: string | null;
  pacienteId: number;
  pacienteNombre: string;
  numeroHistoriaClinica: string;
  camaId: number;
  camaCodigo: string;
  camaUbicacion?: string | null;
  fechaIngreso: string;
  motivoIngreso: string;
  diagnostico?: string | null;
  estado: EstadoInternacion;
  fechaAlta?: string | null;
  motivoAlta?: string | null;
  notas: NotaEnfermeriaResponse[];
}

export interface IngresarInternacionRequest {
  admisionId: number;
  camaId: number;
  motivoIngreso: string;
  diagnostico?: string | null;
}

export interface NotaEnfermeriaRequest {
  nota: string;
  temperatura?: number | null;
  frecuenciaCardiaca?: number | null;
  frecuenciaRespiratoria?: number | null;
  presionSistolica?: number | null;
  presionDiastolica?: number | null;
  saturacionOxigeno?: number | null;
}

export interface InternacionQueryParams {
  page?: number;
  pageSize?: number;
  search?: string;
  estado?: EstadoInternacion;
}
