"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  anularLiquidacion,
  crearLiquidacion,
  getLiquidaciones,
  getTurnosPorLiquidar,
  liquidarLiquidacion,
} from "../api/liquidacion.api";
import { liquidacionKeys } from "../api/liquidacion.key";
import type {
  AnularLiquidacionRequest,
  ConfirmarLiquidacionRequest,
  CrearLiquidacionRequest,
  LiquidacionQueryParams,
} from "../types/liquidacion.types";

export function useLiquidaciones(params?: LiquidacionQueryParams) {
  return useQuery({
    queryKey: liquidacionKeys.list(params as Record<string, unknown>),
    queryFn: () => getLiquidaciones(params),
  });
}

export function useTurnosPorLiquidar(enabled = true) {
  return useQuery({
    queryKey: liquidacionKeys.turnosPorLiquidar(),
    queryFn: getTurnosPorLiquidar,
    enabled,
  });
}

function useInvalidar() {
  const queryClient = useQueryClient();
  return () => queryClient.invalidateQueries({ queryKey: liquidacionKeys.all });
}

export function useCrearLiquidacion() {
  const invalidar = useInvalidar();
  return useMutation({
    mutationFn: (data: CrearLiquidacionRequest) => crearLiquidacion(data),
    onSuccess: invalidar,
  });
}

export function useLiquidarLiquidacion() {
  const invalidar = useInvalidar();
  return useMutation({
    mutationFn: (v: { id: number; data: ConfirmarLiquidacionRequest }) =>
      liquidarLiquidacion(v.id, v.data),
    onSuccess: invalidar,
  });
}

export function useAnularLiquidacion() {
  const invalidar = useInvalidar();
  return useMutation({
    mutationFn: (v: { id: number; data: AnularLiquidacionRequest }) =>
      anularLiquidacion(v.id, v.data),
    onSuccess: invalidar,
  });
}
