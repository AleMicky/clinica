import { apiClient } from "@/lib/api/api-client";
import type {
  CamaRequest,
  CamaResponse,
  EstadoCama,
  IngresarInternacionRequest,
  InternacionQueryParams,
  InternacionResponse,
  NotaEnfermeriaRequest,
  PagedResult,
} from "../types/internacion.types";

export const internacionKeys = {
  all: ["internaciones"] as const,
  list: (params?: Record<string, unknown>) => [...internacionKeys.all, "list", params] as const,
  detail: (id: number) => [...internacionKeys.all, "detail", id] as const,
  camas: (estado?: EstadoCama) => ["camas", estado ?? "todas"] as const,
};

export async function getInternaciones(params?: InternacionQueryParams) {
  const r = await apiClient.get<PagedResult<InternacionResponse>>("/internaciones", { params });
  return r.data;
}

export async function getInternacion(id: number) {
  const r = await apiClient.get<InternacionResponse>(`/internaciones/${id}`);
  return r.data;
}

export async function ingresarInternacion(data: IngresarInternacionRequest) {
  const r = await apiClient.post<InternacionResponse>("/internaciones", data);
  return r.data;
}

export async function trasladarInternacion(id: number, camaId: number) {
  const r = await apiClient.post<InternacionResponse>(`/internaciones/${id}/trasladar`, { camaId });
  return r.data;
}

export async function altaInternacion(id: number, motivoAlta: string) {
  const r = await apiClient.post<InternacionResponse>(`/internaciones/${id}/alta`, { motivoAlta });
  return r.data;
}

export async function agregarNota(id: number, data: NotaEnfermeriaRequest) {
  const r = await apiClient.post<InternacionResponse>(`/internaciones/${id}/notas`, data);
  return r.data;
}

export async function getCamas(estado?: EstadoCama) {
  const r = await apiClient.get<CamaResponse[]>("/camas", { params: { estado } });
  return r.data;
}

export async function crearCama(data: CamaRequest) {
  const r = await apiClient.post<CamaResponse>("/camas", data);
  return r.data;
}

export async function actualizarCama(id: number, data: CamaRequest) {
  const r = await apiClient.put<CamaResponse>(`/camas/${id}`, data);
  return r.data;
}
