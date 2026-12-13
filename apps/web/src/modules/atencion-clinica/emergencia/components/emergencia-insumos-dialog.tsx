"use client";

import * as React from "react";
import { Controller, useFieldArray, useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { Ban, Pill, Plus, Trash2 } from "lucide-react";
import { toast } from "sonner";
import { FormDialog } from "@/components/shared";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";
import { getApiErrorMessage } from "@/lib/api/api-error";
import { AlmacenAutocomplete, useAlmacenes } from "@/modules/almacenes/almacen";
import { ProductoAutocomplete } from "@/modules/almacenes/producto";
import { FieldError } from "../../internacion/components/internacion-dialogs";
import { formatDatetime } from "../../shared/format";
import {
  useAnularEmergenciaInsumo,
  useEmergenciaInsumos,
  useRegistrarEmergenciaInsumos,
} from "../hooks/use-emergencias";
import {
  anularInsumoSchema,
  nuevosInsumosSchema,
  type AnularInsumoFormValues,
  type InsumoFilaValues,
  type NuevosInsumosFormValues,
} from "../schemas/emergencia.schema";
import {
  ESTADOS_DISPENSACION_INSUMO,
  type EmergenciaInsumoResponse,
  type EmergenciaResponse,
} from "../types/emergencia.types";
import { construirPayloadInsumos, emergenciaAdmiteInsumos } from "./emergencia-insumos.logic";

const CODIGO_ALMACEN_URGENCIAS = "ALM-URG";
const FILA_VACIA: InsumoFilaValues = { productoId: 0, cantidad: "1", observacion: "" };

interface Props {
  readonly open: boolean;
  readonly onOpenChange: (open: boolean) => void;
  readonly emergencia: EmergenciaResponse;
}

export function EmergenciaInsumosDialog({ open, onOpenChange, emergencia }: Props) {
  const admite = emergenciaAdmiteInsumos(emergencia.estado);
  const { data: insumos, isLoading } = useEmergenciaInsumos(emergencia.id, open);
  const registrar = useRegistrarEmergenciaInsumos(emergencia.id);
  const [anulando, setAnulando] = React.useState<EmergenciaInsumoResponse | null>(null);

  // Almacén predeterminado: la farmacia de urgencias.
  const { data: almacenes } = useAlmacenes({ search: CODIGO_ALMACEN_URGENCIAS, pageSize: 10 });
  const almacenUrgenciasId = React.useMemo(
    () => (almacenes?.items ?? []).find((a) => a.codigo === CODIGO_ALMACEN_URGENCIAS)?.id ?? null,
    [almacenes],
  );

  const {
    control,
    register,
    handleSubmit,
    reset,
    setError,
    getValues,
    formState: { errors },
  } = useForm<NuevosInsumosFormValues>({
    resolver: zodResolver(nuevosInsumosSchema),
    defaultValues: { almacenId: 0, filas: [FILA_VACIA] },
  });
  const { fields, append, remove } = useFieldArray({ control, name: "filas" });

  const onSubmit = handleSubmit(async (values) => {
    const r = construirPayloadInsumos(values, almacenUrgenciasId);
    if (!r.ok) {
      if (r.campo === "almacenId") setError("almacenId", { message: r.mensaje });
      else setError(`filas.${r.fila}.${r.campo}`, { message: r.mensaje });
      return;
    }
    try {
      await registrar.mutateAsync(r.payload);
      toast.success(
        emergencia.admisionId
          ? "Insumos registrados y cargados a la admisión."
          : "Insumos registrados: pendientes de pago en caja.",
      );
      // Se conserva el almacén para cargar otro grupo de insumos.
      reset({ almacenId: getValues("almacenId"), filas: [FILA_VACIA] });
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  });

  return (
    <>
      <FormDialog
        open={open}
        onOpenChange={onOpenChange}
        title={`Insumos · ${emergencia.pacienteNombre}`}
        description={
          emergencia.admisionId
            ? `${emergencia.numero} · se carga a la admisión y se descuenta del almacén`
            : `${emergencia.numero} · sin admisión: queda por cobrar en caja y Farmacia entrega al cobrarse`
        }
        icon={Pill}
        size="3xl"
        showFooter={false}
      >
        <div className="space-y-4">
          {admite && (
            <form onSubmit={onSubmit} className="space-y-3">
              <div className="space-y-1.5 sm:max-w-sm">
                <Label>Almacén</Label>
                <Controller
                  control={control}
                  name="almacenId"
                  render={({ field }) => (
                    <AlmacenAutocomplete
                      value={field.value > 0 ? field.value : almacenUrgenciasId}
                      onValueChange={(v) => field.onChange(v ?? 0)}
                      error={Boolean(errors.almacenId)}
                      placeholder="Seleccionar almacén..."
                    />
                  )}
                />
                <FieldError message={errors.almacenId?.message} />
              </div>

              <div className="space-y-2">
                {fields.map((f, idx) => (
                  <div key={f.id} className="grid grid-cols-1 sm:grid-cols-12 gap-2 items-start">
                    <div className="space-y-1 sm:col-span-5">
                      {idx === 0 && (
                        <Label>
                          Producto <span className="text-destructive">*</span>
                        </Label>
                      )}
                      <Controller
                        control={control}
                        name={`filas.${idx}.productoId`}
                        render={({ field }) => (
                          <ProductoAutocomplete
                            value={field.value > 0 ? field.value : null}
                            onValueChange={(v) => field.onChange(v ?? 0)}
                            error={Boolean(errors.filas?.[idx]?.productoId)}
                            placeholder="Buscar producto..."
                          />
                        )}
                      />
                      <FieldError message={errors.filas?.[idx]?.productoId?.message} />
                    </div>
                    <div className="space-y-1 sm:col-span-2">
                      {idx === 0 && (
                        <Label htmlFor={`ins-cantidad-${idx}`}>
                          Cantidad <span className="text-destructive">*</span>
                        </Label>
                      )}
                      <Input
                        id={`ins-cantidad-${idx}`}
                        inputMode="decimal"
                        aria-invalid={Boolean(errors.filas?.[idx]?.cantidad)}
                        {...register(`filas.${idx}.cantidad`)}
                      />
                      <FieldError message={errors.filas?.[idx]?.cantidad?.message} />
                    </div>
                    <div className="space-y-1 sm:col-span-4">
                      {idx === 0 && <Label htmlFor={`ins-obs-${idx}`}>Observación</Label>}
                      <Input
                        id={`ins-obs-${idx}`}
                        aria-invalid={Boolean(errors.filas?.[idx]?.observacion)}
                        {...register(`filas.${idx}.observacion`)}
                      />
                      <FieldError message={errors.filas?.[idx]?.observacion?.message} />
                    </div>
                    <div className={idx === 0 ? "sm:col-span-1 sm:pt-[22px]" : "sm:col-span-1"}>
                      <Button
                        type="button"
                        size="icon"
                        variant="ghost"
                        className="size-9"
                        aria-label="Quitar fila"
                        disabled={fields.length === 1}
                        onClick={() => remove(idx)}
                      >
                        <Trash2 className="size-3.5" />
                      </Button>
                    </div>
                  </div>
                ))}
              </div>

              <div className="flex items-center justify-between gap-2">
                <Button type="button" size="sm" variant="outline" className="h-8 gap-1" onClick={() => append(FILA_VACIA)}>
                  <Plus className="size-3.5" />
                  Agregar otro producto
                </Button>
                <Button type="submit" size="sm" className="h-8 gap-1" disabled={registrar.isPending}>
                  {fields.length > 1 ? `Registrar ${fields.length} insumos` : "Registrar insumo"}
                </Button>
              </div>
            </form>
          )}
          {!admite && (
            <p className="text-xs text-muted-foreground">
              La emergencia está cerrada: ya no se pueden registrar insumos, solo anular los existentes.
            </p>
          )}

          <div className="rounded-xl border border-border/70 divide-y divide-border/60">
            {isLoading && <p className="p-3 text-xs text-muted-foreground">Cargando…</p>}
            {!isLoading && (insumos ?? []).length === 0 && (
              <p className="p-3 text-xs text-muted-foreground">Aún no se registraron insumos.</p>
            )}
            {(insumos ?? []).map((i) => (
              <div key={i.id} className="flex items-center justify-between gap-3 p-2.5">
                <div className="min-w-0">
                  <p className="text-xs font-semibold truncate">
                    {i.productoNombre ?? `Producto ${i.productoId}`} × {i.cantidad}
                  </p>
                  <p className="text-[11px] text-muted-foreground truncate">
                    {i.almacenNombre} · {formatDatetime(i.fecha)} · Bs {i.total.toFixed(2)}
                    {i.dispensacionNumero && ` · ${i.dispensacionNumero}`}
                    {i.observacion && ` · ${i.observacion}`}
                  </p>
                </div>
                <div className="flex items-center gap-2 shrink-0">
                  <Badge variant="outline" className="text-[10px]">
                    {i.estado === "anulado"
                      ? "Anulado"
                      : i.dispensacionEstado
                        ? ESTADOS_DISPENSACION_INSUMO[i.dispensacionEstado]
                        : "Registrado"}
                  </Badge>
                  {i.estado === "registrado" && (
                    <Button
                      type="button"
                      size="sm"
                      variant="outline"
                      className="h-7 px-2 text-xs gap-1"
                      onClick={() => setAnulando(i)}
                    >
                      <Ban className="size-3.5" />
                      Anular
                    </Button>
                  )}
                </div>
              </div>
            ))}
          </div>
        </div>
      </FormDialog>
      {anulando && (
        <AnularInsumoDialog
          open
          onOpenChange={(o) => !o && setAnulando(null)}
          emergenciaId={emergencia.id}
          insumo={anulando}
        />
      )}
    </>
  );
}

function AnularInsumoDialog({
  open,
  onOpenChange,
  emergenciaId,
  insumo,
}: {
  readonly open: boolean;
  readonly onOpenChange: (open: boolean) => void;
  readonly emergenciaId: number;
  readonly insumo: EmergenciaInsumoResponse;
}) {
  const anular = useAnularEmergenciaInsumo(emergenciaId);
  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<AnularInsumoFormValues>({
    resolver: zodResolver(anularInsumoSchema),
    defaultValues: { motivoAnulacion: "" },
  });

  const onSubmit = handleSubmit(async (values) => {
    try {
      await anular.mutateAsync({ insumoId: insumo.id, data: { motivoAnulacion: values.motivoAnulacion } });
      toast.success("Insumo anulado: stock y cobro revertidos.");
      onOpenChange(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  });

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title="Anular insumo"
      description={`${insumo.productoNombre ?? ""} × ${insumo.cantidad}: se anula la dispensación, se devuelve el stock y se revierte el cobro`}
      icon={Ban}
      size="md"
      onSubmit={onSubmit}
      isSubmitting={anular.isPending}
      submitLabel="Anular insumo"
      submitVariant="destructive"
    >
      <div className="space-y-1.5">
        <Label htmlFor="ins-motivo">
          Motivo <span className="text-destructive">*</span>
        </Label>
        <Textarea id="ins-motivo" rows={3} aria-invalid={Boolean(errors.motivoAnulacion)} {...register("motivoAnulacion")} />
        <FieldError message={errors.motivoAnulacion?.message} />
      </div>
    </FormDialog>
  );
}
