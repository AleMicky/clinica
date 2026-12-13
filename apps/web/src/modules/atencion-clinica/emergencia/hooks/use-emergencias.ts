"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  anularEmergenciaInsumo,
  anularEmergenciaServicio,
  getEmergenciaCuenta,
  getEmergenciaServicios,
  registrarEmergenciaServicios,
  cerrarEmergencia,
  emergenciaKeys,
  getEmergenciaInsumos,
  getEmergencias,
  iniciarAtencion,
  registrarEmergencia,
  registrarEmergenciaInsumos,
} from "../api/emergencia.api";
import type {
  AnularEmergenciaInsumoRequest,
  AnularEmergenciaServicioRequest,
  RegistrarEmergenciaServiciosLoteRequest,
  CerrarEmergenciaRequest,
  EmergenciaQueryParams,
  RegistrarEmergenciaInsumosLoteRequest,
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
        // Al dar el alta la admisión pasa a venta.
        qc.invalidateQueries({ queryKey: ["admisiones"] }),
        qc.invalidateQueries({ queryKey: ["ventas"] }),
      ]),
  });
}

export function useEmergenciaInsumos(emergenciaId: number, enabled = true) {
  return useQuery({
    queryKey: emergenciaKeys.insumos(emergenciaId),
    queryFn: () => getEmergenciaInsumos(emergenciaId),
    enabled: enabled && emergenciaId > 0,
  });
}

/** Registrar o anular un insumo genera o anula una dispensación y mueve stock: se refrescan también esas vistas. */
function useInvalidarInsumos(emergenciaId: number) {
  const qc = useQueryClient();
  return () =>
    Promise.all([
      qc.invalidateQueries({ queryKey: emergenciaKeys.insumos(emergenciaId) }),
      qc.invalidateQueries({ queryKey: emergenciaKeys.cuenta(emergenciaId) }),
      qc.invalidateQueries({ queryKey: ["existencias"] }),
      qc.invalidateQueries({ queryKey: ["kardex"] }),
      qc.invalidateQueries({ queryKey: ["movimientos-inventario"] }),
      qc.invalidateQueries({ queryKey: ["dispensaciones"] }),
    ]);
}

export function useRegistrarEmergenciaInsumos(emergenciaId: number) {
  const invalidar = useInvalidarInsumos(emergenciaId);
  return useMutation({
    mutationFn: (d: RegistrarEmergenciaInsumosLoteRequest) => registrarEmergenciaInsumos(emergenciaId, d),
    onSuccess: invalidar,
  });
}

export function useAnularEmergenciaInsumo(emergenciaId: number) {
  const invalidar = useInvalidarInsumos(emergenciaId);
  return useMutation({
    mutationFn: (v: { insumoId: number; data: AnularEmergenciaInsumoRequest }) =>
      anularEmergenciaInsumo(emergenciaId, v.insumoId, v.data),
    onSuccess: invalidar,
  });
}

export function useEmergenciaServicios(emergenciaId: number, enabled = true) {
  return useQuery({
    queryKey: emergenciaKeys.servicios(emergenciaId),
    queryFn: () => getEmergenciaServicios(emergenciaId),
    enabled: enabled && emergenciaId > 0,
  });
}

export function useEmergenciaCuenta(emergenciaId: number, enabled = true) {
  return useQuery({
    queryKey: emergenciaKeys.cuenta(emergenciaId),
    queryFn: () => getEmergenciaCuenta(emergenciaId),
    enabled: enabled && emergenciaId > 0,
  });
}

/** Un servicio nuevo o anulado cambia la cuenta y la admisión que la respalda. */
function useInvalidarServicios(emergenciaId: number) {
  const qc = useQueryClient();
  return () =>
    Promise.all([
      qc.invalidateQueries({ queryKey: emergenciaKeys.servicios(emergenciaId) }),
      qc.invalidateQueries({ queryKey: emergenciaKeys.cuenta(emergenciaId) }),
      qc.invalidateQueries({ queryKey: emergenciaKeys.all }),
      qc.invalidateQueries({ queryKey: ["admisiones"] }),
    ]);
}

export function useRegistrarEmergenciaServicios(emergenciaId: number) {
  const invalidar = useInvalidarServicios(emergenciaId);
  return useMutation({
    mutationFn: (d: RegistrarEmergenciaServiciosLoteRequest) => registrarEmergenciaServicios(emergenciaId, d),
    onSuccess: invalidar,
  });
}

export function useAnularEmergenciaServicio(emergenciaId: number) {
  const invalidar = useInvalidarServicios(emergenciaId);
  return useMutation({
    mutationFn: (v: { servicioId: number; data: AnularEmergenciaServicioRequest }) =>
      anularEmergenciaServicio(emergenciaId, v.servicioId, v.data),
    onSuccess: invalidar,
  });
}
