"use client";

import * as React from "react";
import { useForm, Controller, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { toast } from "sonner";
import { Boxes, Loader2, Warehouse, Package, Info } from "lucide-react";

import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Button } from "@/components/ui/button";
import { Label } from "@/components/ui/label";

import {
  existenciaSchema,
  type ExistenciaFormValues,
} from "../schemas/existencia.schema";
import { useCreateExistencia, useExistencias } from "../hooks/use-existencia";
import { AlmacenAutocomplete } from "../../almacen";
import { ProductoAutocomplete } from "../../producto";
import { getApiErrorMessage } from "@/lib/api/api-error";

interface ExistenciaFormDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onSuccessCallback?: () => void;
}

/**
 * Registra el producto en un almacén con existencia vacía. El stock y el costo promedio no se
 * capturan aquí: entran únicamente mediante movimientos de inventario.
 */
export function ExistenciaFormDialog({
  open,
  onOpenChange,
  onSuccessCallback,
}: ExistenciaFormDialogProps) {
  const [keepOpen, setKeepOpen] = React.useState(false);

  const createMutation = useCreateExistencia();

  const {
    handleSubmit,
    control,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<ExistenciaFormValues>({
    resolver: zodResolver(existenciaSchema),
    defaultValues: { almacenId: 0, productoId: 0 },
  });

  const selectedAlmacenId = useWatch({ control, name: "almacenId" });
  const selectedProductoId = useWatch({ control, name: "productoId" });

  const { data: existenciasData } = useExistencias(
    selectedAlmacenId && selectedProductoId
      ? {
          almacenId: Number(selectedAlmacenId),
          productoId: Number(selectedProductoId),
          pageSize: 100,
        }
      : undefined
  );

  const existingRecord = React.useMemo(() => {
    if (!existenciasData?.items) return null;
    return (
      existenciasData.items.find(
        (item) => item.productoId === Number(selectedProductoId)
      ) || null
    );
  }, [existenciasData, selectedProductoId]);

  React.useEffect(() => {
    if (open) {
      reset({ almacenId: 0, productoId: 0 });
    }
  }, [open, reset]);

  const onSubmit = async (values: ExistenciaFormValues) => {
    try {
      await createMutation.mutateAsync({
        almacenId: Number(values.almacenId),
        productoId: Number(values.productoId),
      });
      toast.success("Existencia registrada exitosamente.");
      onSuccessCallback?.();

      if (keepOpen) {
        reset({ almacenId: values.almacenId, productoId: 0 });
      } else {
        onOpenChange(false);
      }
    } catch (caught) {
      toast.error(getApiErrorMessage(caught));
    }
  };

  const isLoading = createMutation.isPending || isSubmitting;

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="sm:max-w-xl p-6">
        <DialogHeader className="space-y-1">
          <DialogTitle className="flex items-center gap-2 text-base sm:text-lg font-bold">
            <div className="flex size-9 items-center justify-center rounded-lg bg-primary/10 text-primary">
              <Boxes className="size-5" />
            </div>
            <span>Registrar Nueva Existencia</span>
          </DialogTitle>
          <DialogDescription className="text-xs text-muted-foreground">
            Asocie un producto a un almacén. La existencia se crea en cero.
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit(onSubmit)} className="space-y-4 pt-2">
          <div className="space-y-3">
            <div className="space-y-1.5">
              <Label className="text-xs font-medium text-foreground flex items-center gap-1.5">
                <Warehouse className="size-3.5 text-primary" />
                <span>Almacén</span>
                <span className="text-destructive">*</span>
              </Label>
              <Controller
                name="almacenId"
                control={control}
                render={({ field }) => (
                  <AlmacenAutocomplete
                    value={field.value}
                    onValueChange={(val) => field.onChange(val || 0)}
                    disabled={isLoading}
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
                    onValueChange={(val) => field.onChange(val || 0)}
                    disabled={isLoading}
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

            {existingRecord && (
              <div className="p-2.5 rounded-lg bg-amber-500/10 border border-amber-500/30 text-amber-900 dark:text-amber-200 text-xs flex items-start gap-2">
                <Info className="size-4 text-amber-600 dark:text-amber-400 shrink-0 mt-0.5" />
                <div className="space-y-0.5">
                  <p className="font-semibold text-foreground">
                    Este producto ya tiene existencia en este almacén:
                  </p>
                  <p className="text-[11px] text-muted-foreground">
                    Físico:{" "}
                    <span className="font-mono font-bold text-foreground">
                      {existingRecord.cantidad}
                    </span>{" "}
                    | Reservado:{" "}
                    <span className="font-mono font-bold text-foreground">
                      {existingRecord.cantidadReservada}
                    </span>{" "}
                    | Disponible:{" "}
                    <span className="font-mono font-bold text-emerald-600 dark:text-emerald-400">
                      {existingRecord.cantidadDisponible}
                    </span>
                  </p>
                </div>
              </div>
            )}

            <div className="p-2.5 rounded-lg bg-blue-500/10 border border-blue-500/30 text-blue-900 dark:text-blue-200 text-xs flex items-start gap-2">
              <Info className="size-4 text-blue-600 dark:text-blue-400 shrink-0 mt-0.5" />
              <p className="text-[11px] leading-relaxed">
                Los saldos y el costo promedio los calcula el sistema. Para ingresar
                stock utilice una Recepción de Compra, un Movimiento o un Ajuste de
                inventario.
              </p>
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
                <span>Guardar y Cerrar</span>
              </Button>
            </div>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
