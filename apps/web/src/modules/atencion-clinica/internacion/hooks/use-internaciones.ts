"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  actualizarCama,
  agregarNota,
  altaInternacion,
  crearCama,
  getCamas,
  getInternacion,
  getInternaciones,
  ingresarInternacion,
  internacionKeys,
  trasladarInternacion,
} from "../api/internacion.api";
import type {
  CamaRequest,
  EstadoCama,
  IngresarInternacionRequest,
  InternacionQueryParams,
  NotaEnfermeriaRequest,
} from "../types/internacion.types";

export function useInternaciones(params?: InternacionQueryParams) {
  return useQuery({
    queryKey: internacionKeys.list(params as Record<string, unknown>),
    queryFn: () => getInternaciones(params),
  });
}

export function useInternacion(id: number | null) {
  return useQuery({
    queryKey: internacionKeys.detail(id ?? 0),
    queryFn: () => getInternacion(id as number),
    enabled: id != null,
  });
}

export function useCamas(estado?: EstadoCama, enabled = true) {
  return useQuery({
    queryKey: internacionKeys.camas(estado),
    queryFn: () => getCamas(estado),
    enabled,
  });
}

/** Cualquier cambio en internaciones puede cambiar el estado de las camas, así que se invalida todo. */
function useInvalidar() {
  const qc = useQueryClient();
  return () =>
    Promise.all([
      qc.invalidateQueries({ queryKey: internacionKeys.all }),
      qc.invalidateQueries({ queryKey: ["camas"] }),
    ]);
}

export function useIngresarInternacion() {
  const invalidar = useInvalidar();
  return useMutation({
    mutationFn: (d: IngresarInternacionRequest) => ingresarInternacion(d),
    onSuccess: invalidar,
  });
}

export function useTrasladarInternacion() {
  const invalidar = useInvalidar();
  return useMutation({
    mutationFn: (v: { id: number; camaId: number }) => trasladarInternacion(v.id, v.camaId),
    onSuccess: invalidar,
  });
}

export function useAltaInternacion() {
  const invalidar = useInvalidar();
  return useMutation({
    mutationFn: (v: { id: number; motivoAlta: string }) => altaInternacion(v.id, v.motivoAlta),
    onSuccess: invalidar,
  });
}

export function useAgregarNota() {
  const invalidar = useInvalidar();
  return useMutation({
    mutationFn: (v: { id: number; data: NotaEnfermeriaRequest }) => agregarNota(v.id, v.data),
    onSuccess: invalidar,
  });
}

export function useGuardarCama() {
  const invalidar = useInvalidar();
  return useMutation({
    mutationFn: (v: { id?: number; data: CamaRequest }) =>
      v.id ? actualizarCama(v.id, v.data) : crearCama(v.data),
    onSuccess: invalidar,
  });
}
