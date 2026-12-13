import { apiClient } from "@/lib/api/api-client";
import type {
  AnularEmergenciaInsumoRequest,
  AnularEmergenciaServicioRequest,
  EmergenciaCuentaResponse,
  EmergenciaServicioResponse,
  RegistrarEmergenciaServiciosLoteRequest,
  CerrarEmergenciaRequest,
  EmergenciaInsumoResponse,
  RegistrarEmergenciaInsumosLoteRequest,
  EmergenciaQueryParams,
  EmergenciaResponse,
  PagedResult,
  RegistrarEmergenciaRequest,
} from "../types/emergencia.types";

export const emergenciaKeys = {
  all: ["emergencias"] as const,
  servicios: (emergenciaId: number) => [...emergenciaKeys.all, "servicios", emergenciaId] as const,
  cuenta: (emergenciaId: number) => [...emergenciaKeys.all, "cuenta", emergenciaId] as const,
  insumos: (emergenciaId: number) => [...emergenciaKeys.all, "insumos", emergenciaId] as const,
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

export async function iniciarAtencion(id: number) {
  const r = await apiClient.post<EmergenciaResponse>(`/emergencias/${id}/iniciar-atencion`);
  return r.data;
}

export async function cerrarEmergencia(id: number, data: CerrarEmergenciaRequest) {
  const r = await apiClient.post<EmergenciaResponse>(`/emergencias/${id}/cerrar`, data);
  return r.data;
}

export async function getEmergenciaInsumos(emergenciaId: number) {
  const r = await apiClient.get<EmergenciaInsumoResponse[]>(`/emergencias/${emergenciaId}/insumos`);
  return r.data;
}

export async function registrarEmergenciaInsumos(emergenciaId: number, data: RegistrarEmergenciaInsumosLoteRequest) {
  const r = await apiClient.post<EmergenciaInsumoResponse[]>(`/emergencias/${emergenciaId}/insumos/lote`, data);
  return r.data;
}

export async function anularEmergenciaInsumo(
  emergenciaId: number,
  insumoId: number,
  data: AnularEmergenciaInsumoRequest,
) {
  const r = await apiClient.post<EmergenciaInsumoResponse>(
    `/emergencias/${emergenciaId}/insumos/${insumoId}/anular`,
    data,
  );
  return r.data;
}

export async function getEmergenciaServicios(emergenciaId: number) {
  const r = await apiClient.get<EmergenciaServicioResponse[]>(`/emergencias/${emergenciaId}/servicios`);
  return r.data;
}

export async function registrarEmergenciaServicios(emergenciaId: number, data: RegistrarEmergenciaServiciosLoteRequest) {
  const r = await apiClient.post<EmergenciaServicioResponse[]>(`/emergencias/${emergenciaId}/servicios/lote`, data);
  return r.data;
}

export async function anularEmergenciaServicio(
  emergenciaId: number,
  servicioId: number,
  data: AnularEmergenciaServicioRequest,
) {
  const r = await apiClient.post<EmergenciaServicioResponse>(
    `/emergencias/${emergenciaId}/servicios/${servicioId}/anular`,
    data,
  );
  return r.data;
}

export async function getEmergenciaCuenta(emergenciaId: number) {
  const r = await apiClient.get<EmergenciaCuentaResponse>(`/emergencias/${emergenciaId}/cuenta`);
  return r.data;
}
