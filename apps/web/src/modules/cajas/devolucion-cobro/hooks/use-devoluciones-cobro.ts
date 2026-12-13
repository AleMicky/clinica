"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  anularDevolucionCobro,
  crearDevolucionCobro,
  getDevolucionesCobro,
} from "../api/devolucion-cobro.api";
import { devolucionCobroKeys } from "../api/devolucion-cobro.key";
import type {
  AnularDevolucionCobroRequest,
  CreateDevolucionCobroRequest,
  DevolucionCobroQueryParams,
} from "../types/devolucion-cobro.types";

export function useDevolucionesCobro(
  params?: DevolucionCobroQueryParams,
  enabled = true
) {
  return useQuery({
    queryKey: devolucionCobroKeys.list(params as Record<string, unknown>),
    queryFn: () => getDevolucionesCobro(params),
    enabled,
  });
}

/** Una devolución mueve el cobro, la venta, los movimientos de caja y el arqueo esperado. */
function useInvalidarEfectosDeDevolucion() {
  const queryClient = useQueryClient();

  return () => {
    for (const key of [
      devolucionCobroKeys.all,
      ["cobros"],
      ["ventas"],
      ["cajas"],
      ["turnos-caja"],
      ["movimientos-caja"],
      ["arqueos-caja"],
    ]) {
      void queryClient.invalidateQueries({ queryKey: key, refetchType: "all" });
    }
  };
}

export function useCrearDevolucionCobro() {
  const invalidar = useInvalidarEfectosDeDevolucion();

  return useMutation({
    mutationFn: (data: CreateDevolucionCobroRequest) =>
      crearDevolucionCobro(data),
    onSuccess: invalidar,
  });
}

export function useAnularDevolucionCobro() {
  const invalidar = useInvalidarEfectosDeDevolucion();

  return useMutation({
    mutationFn: ({
      id,
      data,
    }: {
      id: number;
      data: AnularDevolucionCobroRequest;
    }) => anularDevolucionCobro(id, data),
    onSuccess: invalidar,
  });
}
