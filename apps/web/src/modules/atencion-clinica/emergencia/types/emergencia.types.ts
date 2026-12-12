import type { PagedResult, SignosVitales } from "../../shared/format";

export type { PagedResult };

/** 1 = más urgente. Coincide con el enum PrioridadTriaje de la API. */
export type PrioridadTriaje =
  | "resucitacion"
  | "emergencia"
  | "urgencia"
  | "menosUrgente"
  | "noUrgente";

export type EstadoEmergencia = "enEspera" | "enAtencion" | "alta" | "internado" | "derivado";

export interface EmergenciaResponse extends SignosVitales {
  id: number;
  numero: string;
  admisionId: number;
  admisionNumero: string;
  pacienteId: number;
  pacienteNombre: string;
  numeroHistoriaClinica: string;
  fechaHoraIngreso: string;
  motivoConsulta: string;
  prioridad: PrioridadTriaje;
  estado: EstadoEmergencia;
  fechaHoraAtencion?: string | null;
  fechaHoraEgreso?: string | null;
  conducta?: string | null;
  internacionId?: number | null;
  internacionNumero?: string | null;
}

export interface RegistrarEmergenciaRequest {
  admisionId: number;
  motivoConsulta: string;
  prioridad: PrioridadTriaje;
  signos?: SignosVitales;
}

export interface ActualizarTriajeRequest {
  prioridad: PrioridadTriaje;
  signos?: SignosVitales;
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

export const PRIORIDADES: Array<{
  value: PrioridadTriaje;
  nivel: number;
  label: string;
  className: string;
}> = [
  { value: "resucitacion", nivel: 1, label: "I · Resucitación", className: "bg-red-600 text-white border-red-700" },
  { value: "emergencia", nivel: 2, label: "II · Emergencia", className: "bg-orange-500 text-white border-orange-600" },
  { value: "urgencia", nivel: 3, label: "III · Urgencia", className: "bg-yellow-400 text-yellow-950 border-yellow-500" },
  { value: "menosUrgente", nivel: 4, label: "IV · Menos urgente", className: "bg-green-500 text-white border-green-600" },
  { value: "noUrgente", nivel: 5, label: "V · No urgente", className: "bg-sky-500 text-white border-sky-600" },
];

export const ESTADOS_EMERGENCIA: Record<EstadoEmergencia, string> = {
  enEspera: "En espera",
  enAtencion: "En atención",
  alta: "Alta",
  internado: "Internado",
  derivado: "Derivado",
};
