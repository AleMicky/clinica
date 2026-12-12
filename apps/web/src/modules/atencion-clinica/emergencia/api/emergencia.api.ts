import { apiClient } from "@/lib/api/api-client";
import type {
  ActualizarTriajeRequest,
  CerrarEmergenciaRequest,
  EmergenciaQueryParams,
  EmergenciaResponse,
  PagedResult,
  RegistrarEmergenciaRequest,
} from "../types/emergencia.types";

export const emergenciaKeys = {
  all: ["emergencias"] as const,
  list: (params?: Record<string, unknown>) => [...emergenciaKeys.all, "list", params] as const,
};

export async function getEmergencias(params?: EmergenciaQueryParams) {
  const r = await apiClient.get<PagedResult<EmergenciaResponse>>("/emergencias", { params });
  return r.data;
}

export async function registrarEmergencia(data: RegistrarEmergenciaRequest) {
  const r = await apiClient.post<EmergenciaResponse>("/emergencias", data);
  return r.data;
}

export async function actualizarTriaje(id: number, data: ActualizarTriajeRequest) {
  const r = await apiClient.put<EmergenciaResponse>(`/emergencias/${id}/triaje`, data);
  return r.data;
}

export async function iniciarAtencion(id: number) {
  const r = await apiClient.post<EmergenciaResponse>(`/emergencias/${id}/iniciar-atencion`);
  return r.data;
}

export async function cerrarEmergencia(id: number, data: CerrarEmergenciaRequest) {
  const r = await apiClient.post<EmergenciaResponse>(`/emergencias/${id}/cerrar`, data);
  return r.data;
}
