"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  anularCargoInsumo,
  cargoInsumoKeys,
  enviarCargoACaja,
  getCargosInsumo,
  getStockInsumos,
  registrarCargoInsumo,
} from "../api/cargo-insumo.api";
import type { OrigenInsumo, RegistrarCargoInsumoRequest } from "../types/cargo-insumo.types";

export function useCargosInsumo(origen: OrigenInsumo, id: number) {
  return useQuery({
    queryKey: cargoInsumoKeys.porOrigen(origen, id),
    queryFn: () => getCargosInsumo(origen, id),
  });
}

export function useStockInsumos(origen: OrigenInsumo, search?: string) {
  return useQuery({
    queryKey: cargoInsumoKeys.stock(origen, search),
    queryFn: () => getStockInsumos(origen, search),
  });
}

/** Los cargos tocan stock y el pendiente de cobro de emergencias/internaciones: se refrescan juntos. */
function useInvalidar() {
  const qc = useQueryClient();
  return () => {
    qc.invalidateQueries({ queryKey: cargoInsumoKeys.all });
    qc.invalidateQueries({ queryKey: ["emergencias"] });
    qc.invalidateQueries({ queryKey: ["internaciones"] });
  };
}

export function useRegistrarCargoInsumo(origen: OrigenInsumo, id: number) {
  const invalidar = useInvalidar();
  return useMutation({
    mutationFn: (data: RegistrarCargoInsumoRequest) => registrarCargoInsumo(origen, id, data),
    onSuccess: invalidar,
  });
}

export function useEnviarCargoACaja() {
  const invalidar = useInvalidar();
  return useMutation({ mutationFn: (id: number) => enviarCargoACaja(id), onSuccess: invalidar });
}

export function useAnularCargoInsumo() {
  const invalidar = useInvalidar();
  return useMutation({
    mutationFn: (v: { id: number; motivo: string }) => anularCargoInsumo(v.id, v.motivo),
    onSuccess: invalidar,
  });
}
