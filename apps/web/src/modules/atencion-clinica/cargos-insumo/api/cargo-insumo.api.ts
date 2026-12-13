import { apiClient } from "@/lib/api/api-client";
import type {
  CargoInsumoResponse,
  InsumoStockResponse,
  OrigenInsumo,
  RegistrarCargoInsumoRequest,
} from "../types/cargo-insumo.types";

export const cargoInsumoKeys = {
  all: ["cargos-insumo"] as const,
  porOrigen: (origen: OrigenInsumo, id: number) => [...cargoInsumoKeys.all, origen, id] as const,
  stock: (origen: OrigenInsumo, search?: string) => [...cargoInsumoKeys.all, "stock", origen, search ?? ""] as const,
};

export async function getCargosInsumo(origen: OrigenInsumo, id: number) {
  const r = await apiClient.get<CargoInsumoResponse[]>(`/cargos-insumo/${origen}/${id}`);
  return r.data;
}

export async function getStockInsumos(origen: OrigenInsumo, search?: string) {
  const r = await apiClient.get<InsumoStockResponse[]>("/cargos-insumo/stock", { params: { origen, search } });
  return r.data;
}

export async function registrarCargoInsumo(origen: OrigenInsumo, id: number, data: RegistrarCargoInsumoRequest) {
  const r = await apiClient.post<CargoInsumoResponse>(`/cargos-insumo/${origen}/${id}`, data);
  return r.data;
}

export async function enviarCargoACaja(id: number) {
  const r = await apiClient.post<CargoInsumoResponse>(`/cargos-insumo/${id}/enviar-caja`);
  return r.data;
}

export async function anularCargoInsumo(id: number, motivoAnulacion: string) {
  const r = await apiClient.post<CargoInsumoResponse>(`/cargos-insumo/${id}/anular`, { motivoAnulacion });
  return r.data;
}
