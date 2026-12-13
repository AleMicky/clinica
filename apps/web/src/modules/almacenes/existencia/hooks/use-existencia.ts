"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  createExistencia,
  deleteExistencia,
  getExistenciaById,
  getExistencias,
} from "../api/existencia.api";
import { existenciaKeys } from "../api/existencia.key";
import type {
  CreateExistenciaRequest,
  ExistenciaQueryParams,
} from "../types/existencia.types";

export function useExistencias(params?: ExistenciaQueryParams) {
  return useQuery({
    queryKey: existenciaKeys.list(params as Record<string, unknown>),
    queryFn: () => getExistencias(params),
  });
}

export function useExistencia(id: number, enabled = true) {
  return useQuery({
    queryKey: existenciaKeys.detail(id),
    queryFn: () => getExistenciaById(id),
    enabled: enabled && id > 0,
  });
}

export function useCreateExistencia() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (data: CreateExistenciaRequest) => createExistencia(data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: existenciaKeys.all });
    },
  });
}

export function useDeleteExistencia() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: (id: number) => deleteExistencia(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: existenciaKeys.all });
    },
  });
}
