"use client";

import * as React from "react";
import { toast } from "sonner";
import { MetodoPagoHeader } from "./metodo-pago-header";
import { MetodoPagoMetricsCards } from "./metodo-pago-metrics";
import { MetodoPagoTable } from "./metodo-pago-table";
import { MetodoPagoFormDialog } from "./metodo-pago-form-dialog";
import { ConfirmDeleteDialog } from "@/components/shared";
import {
  useDeleteMetodoPago,
  useMetodosPago,
} from "../hooks/use-metodos-pago";
import type {
  MetodoPagoMetrics as MetodoPagoMetricsType,
  MetodoPagoResponse,
} from "../types/metodo-pago.types";
import type { ApiErrorLike } from "@/lib/api/api-error";

export function MetodoPagoModuleView() {
  const [formDialogOpen, setFormDialogOpen] = React.useState(false);
  const [metodoToEdit, setMetodoToEdit] =
    React.useState<MetodoPagoResponse | null>(null);

  const [deleteDialogOpen, setDeleteDialogOpen] = React.useState(false);
  const [metodoToDelete, setMetodoToDelete] =
    React.useState<MetodoPagoResponse | null>(null);

  const [currentPage, setCurrentPage] = React.useState(1);
  const [pageSize, setPageSize] = React.useState(10);
  const [searchTerm, setSearchTerm] = React.useState("");

  const {
    data: apiData,
    isLoading,
    refetch,
  } = useMetodosPago({
    page: currentPage,
    pageSize,
    search: searchTerm.trim() || undefined,
  });

  const deleteMutation = useDeleteMetodoPago();

  const metodos = React.useMemo(() => {
    return apiData?.items ?? [];
  }, [apiData]);

  // Cálculo de Métricas
  const metrics: MetodoPagoMetricsType = React.useMemo(() => {
    const total = apiData?.totalItems ?? metodos.length;
    const activos = metodos.filter((m) => m.activo).length;
    const inactivos = metodos.filter((m) => !m.activo).length;
    const requierenReferencia = metodos.filter((m) => m.requiereReferencia).length;

    return {
      totalMetodos: total,
      activos,
      inactivos,
      requierenReferencia,
    };
  }, [apiData, metodos]);

  const handleOpenAdd = () => {
    setMetodoToEdit(null);
    setFormDialogOpen(true);
  };

  const handleOpenEdit = (metodo: MetodoPagoResponse) => {
    setMetodoToEdit(metodo);
    setFormDialogOpen(true);
  };

  const handleOpenDelete = (metodo: MetodoPagoResponse) => {
    setMetodoToDelete(metodo);
    setDeleteDialogOpen(true);
  };

  const handleConfirmDelete = async () => {
    if (!metodoToDelete) return;
    try {
      await deleteMutation.mutateAsync(metodoToDelete.id);
      toast.success(`Método de pago "${metodoToDelete.nombre}" dado de baja.`);
      refetch();
    } catch (caught) {
      const error = caught as ApiErrorLike;
      const msg =
        error?.response?.data?.detail ||
        error?.message ||
        "No se pudo eliminar el método de pago.";
      toast.error(msg);
    }
  };

  return (
    <div className="flex flex-col gap-4 w-full animate-in fade-in-50 duration-300">
      <MetodoPagoHeader onAddClick={handleOpenAdd} />
      <MetodoPagoMetricsCards metrics={metrics} isLoading={isLoading} />
      <MetodoPagoTable
        metodos={metodos}
        isLoading={isLoading}
        totalItems={apiData?.totalItems ?? metodos.length}
        currentPage={currentPage}
        pageSize={pageSize}
        searchTerm={searchTerm}
        onSearchChange={(term) => {
          setSearchTerm(term);
          setCurrentPage(1);
        }}
        onPageChange={setCurrentPage}
        onPageSizeChange={(size) => {
          setPageSize(size);
          setCurrentPage(1);
        }}
        onEdit={handleOpenEdit}
        onDelete={handleOpenDelete}
      />

      <MetodoPagoFormDialog
        open={formDialogOpen}
        onOpenChange={setFormDialogOpen}
        metodoToEdit={metodoToEdit}
        onSuccess={() => refetch()}
      />

      <ConfirmDeleteDialog
        open={deleteDialogOpen}
        onOpenChange={setDeleteDialogOpen}
        title="¿Eliminar método de pago?"
        itemName={metodoToDelete?.nombre}
        confirmLabel="Eliminar Método"
        onConfirm={handleConfirmDelete}
        isLoading={deleteMutation.isPending}
      />
    </div>
  );
}
