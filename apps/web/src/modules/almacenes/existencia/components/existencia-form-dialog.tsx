"use client";

import * as React from "react";
import { useForm, Controller, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { toast } from "sonner";
import { Boxes, Loader2, Warehouse, Package, Calculator, Info } from "lucide-react";

import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Badge } from "@/components/ui/badge";
import { cn } from "@/lib/utils";

import {
  existenciaSchema,
  type ExistenciaFormValues,
} from "../schemas/existencia.schema";
import {
  useCreateExistencia,
  useUpdateExistencia,
  useExistencias,
} from "../hooks/use-existencia";
import type { ExistenciaResponse } from "../types/existencia.types";
import { AlmacenAutocomplete } from "../../almacen";
import { ProductoAutocomplete } from "../../producto";
import type { ApiErrorLike } from "@/lib/api/api-error";

interface ExistenciaFormDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  existenciaToEdit?: ExistenciaResponse | null;
  onSuccessCallback?: () => void;
}

export function ExistenciaFormDialog({
  open,
  onOpenChange,
  existenciaToEdit,
  onSuccessCallback,
}: ExistenciaFormDialogProps) {
  const isEditing = Boolean(existenciaToEdit);
  const [keepOpen, setKeepOpen] = React.useState(false);

  const createMutation = useCreateExistencia();
  const updateMutation = useUpdateExistencia();

  const {
    register,
    handleSubmit,
    control,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<ExistenciaFormValues>({
    resolver: zodResolver(existenciaSchema),
    defaultValues: {
      almacenId: 0,
      productoId: 0,
      cantidad: 0,
      cantidadReservada: 0,
      costoPromedio: 0,
    },
  });

  const selectedAlmacenId = useWatch({ control, name: "almacenId" });
  const selectedProductoId = useWatch({ control, name: "productoId" });
  const watchedCantidad = useWatch({ control, name: "cantidad" }) || 0;
  const watchedReservada = useWatch({ control, name: "cantidadReservada" }) || 0;
  const watchedCostoPromedio = useWatch({ control, name: "costoPromedio" }) || 0;
  const calculatedDisponible = Math.max(0, watchedCantidad - watchedReservada);
  const calculatedValorInventario = watchedCantidad * watchedCostoPromedio;

  const { data: existenciasData } = useExistencias(
    !isEditing && selectedAlmacenId && selectedProductoId
      ? {
          almacenId: Number(selectedAlmacenId),
          productoId: Number(selectedProductoId),
          pageSize: 100,
        }
      : undefined
  );

  const existingRecord = React.useMemo(() => {
    if (isEditing || !existenciasData?.items) return null;
    return (
      existenciasData.items.find(
        (item) => item.productoId === Number(selectedProductoId)
      ) || null
    );
  }, [isEditing, existenciasData, selectedProductoId]);

  React.useEffect(() => {
    if (open) {
      if (existenciaToEdit) {
        reset({
          almacenId: existenciaToEdit.almacenId,
          productoId: existenciaToEdit.productoId,
          cantidad: existenciaToEdit.cantidad,
          cantidadReservada: existenciaToEdit.cantidadReservada,
          costoPromedio: existenciaToEdit.costoPromedio ?? 0,
        });
      } else {
        reset({
          almacenId: 0,
          productoId: 0,
          cantidad: 0,
          cantidadReservada: 0,
          costoPromedio: 0,
        });
      }
    }
  }, [open, existenciaToEdit, reset]);

  const onSubmit = async (values: ExistenciaFormValues) => {
    try {
      if (isEditing && existenciaToEdit) {
        await updateMutation.mutateAsync({
          id: existenciaToEdit.id,
          data: {
            almacenId: Number(values.almacenId),
            productoId: Number(values.productoId),
            cantidad: Number(values.cantidad),
            cantidadReservada: Number(values.cantidadReservada),
            costoPromedio: Number(values.costoPromedio ?? 0),
          },
        });
        toast.success("Existencia actualizada correctamente.");
        onSuccessCallback?.();
        onOpenChange(false);
      } else {
        await createMutation.mutateAsync({
          almacenId: Number(values.almacenId),
          productoId: Number(values.productoId),
          cantidad: Number(values.cantidad),
          cantidadReservada: Number(values.cantidadReservada),
          costoPromedio: Number(values.costoPromedio ?? 0),
        });
        toast.success("Existencia registrada exitosamente.");
        onSuccessCallback?.();

        if (keepOpen) {
          reset({
            almacenId: values.almacenId,
            productoId: 0,
            cantidad: 0,
            cantidadReservada: 0,
            costoPromedio: 0,
          });
        } else {
          onOpenChange(false);
        }
      }
    } catch (caught) {
      const error = caught as ApiErrorLike;
      const errorMsg =
        error?.response?.data?.message ||
        error?.response?.data?.detail ||
        error?.message ||
        "Ocurrió un error al guardar la existencia.";
      toast.error(errorMsg);
    }
  };

  const isLoading =
    createMutation.isPending || updateMutation.isPending || isSubmitting;

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-4xl p-6">
        <DialogHeader className="space-y-1">
          <DialogTitle className="flex items-center gap-2 text-base sm:text-lg font-bold">
            <div className="flex size-9 items-center justify-center rounded-lg bg-primary/10 text-primary">
              <Boxes className="size-5" />
            </div>
            <span>
              {isEditing ? "Modificar Existencia" : "Registrar Nueva Existencia"}
            </span>
          </DialogTitle>
          <DialogDescription className="text-xs text-muted-foreground">
            {isEditing
              ? "Ajuste las cantidades de stock físico y reservado para este registro."
              : "Asocie un producto a un almacén e inicialice sus existencias."}
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit(onSubmit)} className="space-y-4 pt-2">
          {/* Selectores */}
          <div className="space-y-3">
            {/* Almacén */}
            <div className="space-y-1.5">
              <Label className="text-xs font-medium text-foreground flex items-center gap-1.5">
                <Warehouse className="size-3.5 text-primary" />
                <span>Almacén de Destino</span>
                <span className="text-destructive">*</span>
              </Label>
              <Controller
                name="almacenId"
                control={control}
                render={({ field }) => (
                  <AlmacenAutocomplete
                    value={field.value}
                    onValueChange={(val) => field.onChange(val || 0)}
                    disabled={isLoading || isEditing}
                    error={Boolean(errors.almacenId)}
                    placeholder="Seleccionar almacén..."
                  />
                )}
              />
              {errors.almacenId && (
                <p className="text-destructive text-[11px]">
                  {errors.almacenId.message}
                </p>
              )}
            </div>

            {/* Producto */}
            <div className="space-y-1.5">
              <Label className="text-xs font-medium text-foreground flex items-center gap-1.5">
                <Package className="size-3.5 text-primary" />
                <span>Producto</span>
                <span className="text-destructive">*</span>
              </Label>
              <Controller
                name="productoId"
                control={control}
                render={({ field }) => (
                  <ProductoAutocomplete
                    value={field.value}
                    onValueChange={(val) => {
                      field.onChange(val || 0);
                    }}
                    disabled={isLoading || isEditing}
                    error={Boolean(errors.productoId)}
                    placeholder="Buscar producto por código o nombre..."
                  />
                )}
              />
              {errors.productoId && (
                <p className="text-destructive text-[11px]">
                  {errors.productoId.message}
                </p>
              )}
            </div>

            {/* Aviso si ya existe stock previo para este producto */}
            {existingRecord && (
              <div className="p-2.5 rounded-lg bg-amber-500/10 border border-amber-500/30 text-amber-900 dark:text-amber-200 text-xs flex items-start gap-2">
                <Info className="size-4 text-amber-600 dark:text-amber-400 shrink-0 mt-0.5" />
                <div className="space-y-0.5">
                  <p className="font-semibold text-foreground">
                    Existencia actual registrada en este almacén:
                  </p>
                  <p className="text-[11px] text-muted-foreground">
                    Físico: <span className="font-mono font-bold text-foreground">{existingRecord.cantidad}</span> | 
                    Reservado: <span className="font-mono font-bold text-foreground">{existingRecord.cantidadReservada}</span> | 
                    Disponible: <span className="font-mono font-bold text-emerald-600 dark:text-emerald-400">{existingRecord.cantidadDisponible}</span>
                  </p>
                </div>
              </div>
            )}
          </div>

          {/* Cantidades */}
          {/* Cantidades */}
          <div className="p-3.5 bg-muted/30 rounded-xl border border-border/50 space-y-3">
            <div className="p-2.5 rounded-lg bg-blue-500/10 border border-blue-500/30 text-blue-900 dark:text-blue-200 text-xs flex items-start gap-2">
              <Info className="size-4 text-blue-600 dark:text-blue-400 shrink-0 mt-0.5" />
              <p className="text-[11px] leading-relaxed">
                {isEditing
                  ? "Los saldos y costos promedio son calculados y auditados automáticamente por el sistema. Para registrar ingresos, egresos o correcciones, utilice Movimientos o Ajustes de inventario."
                  : "Las existencias se inicializan en 0. Para ingresar stock físico y valorado, utilice una Recepción de Compra, Movimiento o Ajuste de inventario."}
              </p>
            </div>

            <div className="flex items-center justify-between">
              <span className="text-xs font-semibold text-foreground flex items-center gap-1.5">
                <Calculator className="size-3.5 text-primary" />
                <span>Control de Cantidades</span>
              </span>
              <div className="flex items-center gap-1 text-[11px]">
                <span className="text-muted-foreground">Disponible:</span>
                <Badge
                  variant="outline"
                  className="font-mono text-[11px] font-bold bg-emerald-500/10 text-emerald-700 dark:text-emerald-300 border-emerald-500/30 px-1.5 py-0"
                >
                  {calculatedDisponible.toLocaleString()}
                </Badge>
              </div>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              {/* Cantidad Total */}
              <div className="space-y-1">
                <Label
                  htmlFor="cantidad"
                  className="text-xs font-medium text-foreground flex items-center justify-between"
                >
                  <span>Cantidad Físico</span>
                  <span className="text-destructive">*</span>
                </Label>
                <Input
                  id="cantidad"
                  type="number"
                  step="any"
                  min={0}
                  placeholder="0.00"
                  {...register("cantidad", { valueAsNumber: true })}
                  disabled={true}
                  className={cn(
                    "font-mono text-xs h-8 bg-background border-border/60 opacity-80 cursor-not-allowed",
                    errors.cantidad && "border-destructive focus-visible:ring-destructive"
                  )}
                />
                {errors.cantidad && (
                  <p className="text-destructive text-[10px]">
                    {errors.cantidad.message}
                  </p>
                )}
              </div>

              {/* Cantidad Reservada */}
              <div className="space-y-1">
                <Label
                  htmlFor="cantidadReservada"
                  className="text-xs font-medium text-foreground flex items-center justify-between"
                >
                  <span>Cantidad Reservada</span>
                  <span className="text-destructive">*</span>
                </Label>
                <Input
                  id="cantidadReservada"
                  type="number"
                  step="any"
                  min={0}
                  placeholder="0.00"
                  {...register("cantidadReservada", { valueAsNumber: true })}
                  disabled={true}
                  className={cn(
                    "font-mono text-xs h-8 bg-background border-border/60 opacity-80 cursor-not-allowed",
                    errors.cantidadReservada && "border-destructive focus-visible:ring-destructive"
                  )}
                />
                {errors.cantidadReservada && (
                  <p className="text-destructive text-[10px]">
                    {errors.cantidadReservada.message}
                  </p>
                )}
              </div>
            </div>

            {/* Costo y Valorización */}
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 pt-2 border-t border-border/40">
              <div className="space-y-1">
                <Label
                  htmlFor="costoPromedio"
                  className="text-xs font-medium text-foreground flex items-center justify-between"
                >
                  <span>Costo Promedio ($)</span>
                </Label>
                <Input
                  id="costoPromedio"
                  type="number"
                  step="any"
                  min={0}
                  placeholder="0.00"
                  {...register("costoPromedio", { valueAsNumber: true })}
                  disabled={true}
                  className={cn(
                    "font-mono text-xs h-8 bg-background border-border/60 opacity-80 cursor-not-allowed",
                    errors.costoPromedio && "border-destructive focus-visible:ring-destructive"
                  )}
                />
                {errors.costoPromedio && (
                  <p className="text-destructive text-[10px]">
                    {errors.costoPromedio.message}
                  </p>
                )}
              </div>

              <div className="space-y-1">
                <Label className="text-xs font-medium text-muted-foreground">
                  <span>Valor Total Estimado</span>
                </Label>
                <div className="h-8 rounded-md bg-muted/60 border border-border/50 px-3 flex items-center justify-between">
                  <span className="text-[11px] text-muted-foreground font-mono">$</span>
                  <span className="font-mono text-xs font-bold text-foreground">
                    {calculatedValorInventario.toLocaleString(undefined, {
                      minimumFractionDigits: 2,
                      maximumFractionDigits: 2,
                    })}
                  </span>
                </div>
              </div>
            </div>
          </div>

          <DialogFooter className="pt-4 border-t flex flex-col-reverse sm:flex-row sm:justify-between items-center gap-2">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => onOpenChange(false)}
              disabled={isLoading}
              className="h-8 text-xs cursor-pointer w-full sm:w-auto"
            >
              Cancelar
            </Button>

            <div className="flex flex-col sm:flex-row items-center gap-2 w-full sm:w-auto">
              {!isEditing && (
                <Button
                  type="submit"
                  variant="secondary"
                  size="sm"
                  disabled={isLoading}
                  onClick={() => setKeepOpen(true)}
                  className="h-8 text-xs cursor-pointer w-full sm:w-auto"
                >
                  {isLoading && keepOpen && (
                    <Loader2 className="size-3.5 animate-spin mr-1.5" />
                  )}
                  Guardar y agregar otro
                </Button>
              )}
              <Button
                type="submit"
                size="sm"
                disabled={isLoading}
                onClick={() => setKeepOpen(false)}
                className="h-8 text-xs gap-1.5 cursor-pointer shadow-2xs font-medium w-full sm:w-auto"
              >
                {isLoading && !keepOpen && (
                  <Loader2 className="size-3.5 animate-spin" />
                )}
                <span>{isEditing ? "Guardar Cambios" : "Guardar y Cerrar"}</span>
              </Button>
            </div>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
