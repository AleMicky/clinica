import { apiClient } from "@/lib/api/api-client";
import type {
  AnularLiquidacionRequest,
  ConfirmarLiquidacionRequest,
  CrearLiquidacionRequest,
  LiquidacionQueryParams,
  LiquidacionResponse,
  PagedResult,
  TurnoPorLiquidarResponse,
} from "../types/liquidacion.types";

export async function getLiquidaciones(
  params?: LiquidacionQueryParams
): Promise<PagedResult<LiquidacionResponse>> {
  const response = await apiClient.get<PagedResult<LiquidacionResponse>>(
    "/liquidaciones",
    { params }
  );
  return response.data;
}

export async function getTurnosPorLiquidar(): Promise<TurnoPorLiquidarResponse[]> {
  const response = await apiClient.get<TurnoPorLiquidarResponse[]>(
    "/liquidaciones/turnos-por-liquidar"
  );
  return response.data;
}

export async function crearLiquidacion(
  request: CrearLiquidacionRequest
): Promise<LiquidacionResponse> {
  const response = await apiClient.post<LiquidacionResponse>(
    "/liquidaciones",
    request
  );
  return response.data;
}

export async function liquidarLiquidacion(
  id: number,
  request: ConfirmarLiquidacionRequest
): Promise<LiquidacionResponse> {
  const response = await apiClient.post<LiquidacionResponse>(
    `/liquidaciones/${id}/liquidar`,
    request
  );
  return response.data;
}

export async function anularLiquidacion(
  id: number,
  request: AnularLiquidacionRequest
): Promise<LiquidacionResponse> {
  const response = await apiClient.post<LiquidacionResponse>(
    `/liquidaciones/${id}/anular`,
    request
  );
  return response.data;
}
