import { apiClient } from "@/lib/api/api-client";
import type {
  AnularDevolucionCobroRequest,
  CreateDevolucionCobroRequest,
  DevolucionCobroQueryParams,
  DevolucionCobroResponse,
  PagedResult,
} from "../types/devolucion-cobro.types";

export async function getDevolucionesCobro(
  params?: DevolucionCobroQueryParams
): Promise<PagedResult<DevolucionCobroResponse>> {
  const response = await apiClient.get<PagedResult<DevolucionCobroResponse>>(
    "/devoluciones-cobro",
    { params }
  );
  return response.data;
}

export async function crearDevolucionCobro(
  request: CreateDevolucionCobroRequest
): Promise<DevolucionCobroResponse> {
  const response = await apiClient.post<DevolucionCobroResponse>(
    "/devoluciones-cobro",
    request
  );
  return response.data;
}

export async function anularDevolucionCobro(
  id: number,
  request: AnularDevolucionCobroRequest
): Promise<DevolucionCobroResponse> {
  const response = await apiClient.post<DevolucionCobroResponse>(
    `/devoluciones-cobro/${id}/anular`,
    request
  );
  return response.data;
}
