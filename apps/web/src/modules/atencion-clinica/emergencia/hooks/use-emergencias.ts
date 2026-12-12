"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  actualizarTriaje,
  cerrarEmergencia,
  emergenciaKeys,
  getEmergencias,
  iniciarAtencion,
  registrarEmergencia,
} from "../api/emergencia.api";
import type {
  ActualizarTriajeRequest,
  CerrarEmergenciaRequest,
  EmergenciaQueryParams,
  RegistrarEmergenciaRequest,
} from "../types/emergencia.types";

/** La cola cambia con frecuencia: se refresca sola cada 30 s. */
export function useEmergencias(params?: EmergenciaQueryParams) {
  return useQuery({
    queryKey: emergenciaKeys.list(params as Record<string, unknown>),
    queryFn: () => getEmergencias(params),
    refetchInterval: 30_000,
  });
}

function useInvalidar() {
  const qc = useQueryClient();
  return () => qc.invalidateQueries({ queryKey: emergenciaKeys.all });
}

export function useRegistrarEmergencia() {
  const invalidar = useInvalidar();
  return useMutation({
    mutationFn: (d: RegistrarEmergenciaRequest) => registrarEmergencia(d),
    onSuccess: invalidar,
  });
}

export function useActualizarTriaje() {
  const invalidar = useInvalidar();
  return useMutation({
    mutationFn: (v: { id: number; data: ActualizarTriajeRequest }) => actualizarTriaje(v.id, v.data),
    onSuccess: invalidar,
  });
}

export function useIniciarAtencion() {
  const invalidar = useInvalidar();
  return useMutation({
    mutationFn: (id: number) => iniciarAtencion(id),
    onSuccess: invalidar,
  });
}

export function useCerrarEmergencia() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { id: number; data: CerrarEmergenciaRequest }) => cerrarEmergencia(v.id, v.data),
    // Al internar se crea una internación y se ocupa una cama.
    onSuccess: () =>
      Promise.all([
        qc.invalidateQueries({ queryKey: emergenciaKeys.all }),
        qc.invalidateQueries({ queryKey: ["internaciones"] }),
        qc.invalidateQueries({ queryKey: ["camas"] }),
      ]),
  });
}
