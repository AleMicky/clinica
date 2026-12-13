"use client";

import * as React from "react";
import { useForm, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { toast } from "sonner";
import { Ban, Loader2, Undo2 } from "lucide-react";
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
import { Textarea } from "@/components/ui/textarea";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { getApiErrorMessage } from "@/lib/api/api-error";
import type { CobroResponse } from "../../cobro/types/cobro.types";
import { calcularPagosDevolvibles } from "../devolucion-cobro.logic";
import {
  createDevolucionCobroSchema,
  type CreateDevolucionCobroFormValues,
} from "../schemas/devolucion-cobro.schema";
import {
  useAnularDevolucionCobro,
  useCrearDevolucionCobro,
  useDevolucionesCobro,
} from "../hooks/use-devoluciones-cobro";

interface DevolucionCobroDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  cobro?: CobroResponse | null;
  onSuccessCallback?: () => void;
}

function formatMonto(value: number): string {
  return Number(value).toLocaleString("es-BO", {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  });
}

function formatFecha(value?: string | null): string {
  if (!value) return "-";
  const d = new Date(value);
  return Number.isNaN(d.getTime())
    ? "-"
    : d.toLocaleString("es-BO", {
        day: "2-digit",
        month: "short",
        hour: "2-digit",
        minute: "2-digit",
      });
}

export function DevolucionCobroDialog({
  open,
  onOpenChange,
  cobro,
  onSuccessCallback,
}: Readonly<DevolucionCobroDialogProps>) {
  const cobroId = cobro?.id ?? 0;
  const { data: devolucionesData } = useDevolucionesCobro(
    { cobroId, pageSize: 100 },
    open && cobroId > 0
  );
  const crearMutation = useCrearDevolucionCobro();
  const anularMutation = useAnularDevolucionCobro();

  const [anulandoId, setAnulandoId] = React.useState<number | null>(null);
  const [motivoAnulacion, setMotivoAnulacion] = React.useState("");

  const devoluciones = React.useMemo(
    () => devolucionesData?.items ?? [],
    [devolucionesData]
  );

  // Lo que se pagó por cada método y moneda, menos lo ya devuelto (las anuladas no cuentan).
  const pagos = React.useMemo(
    () => calcularPagosDevolvibles(cobro?.detalles ?? [], devoluciones),
    [cobro, devoluciones]
  );

  const {
    register,
    handleSubmit,
    reset,
    setValue,
    setError,
    control,
    formState: { errors },
  } = useForm<CreateDevolucionCobroFormValues>({
    resolver: zodResolver(createDevolucionCobroSchema),
    defaultValues: { pago: "", monto: undefined, motivo: "" },
  });

  const pagoSeleccionado = useWatch({ control, name: "pago" });
  const pago = pagos.find((p) => p.key === pagoSeleccionado) ?? null;

  const cerrar = (value: boolean) => {
    if (!value) {
      setAnulandoId(null);
      setMotivoAnulacion("");
      reset({ pago: "", monto: undefined, motivo: "" });
    }
    onOpenChange(value);
  };

  if (!cobro) return null;

  const onSubmit = async (values: CreateDevolucionCobroFormValues) => {
    const elegido = pagos.find((p) => p.key === values.pago);
    if (!elegido) return;

    if (values.monto > elegido.restante) {
      setError("monto", {
        message: `Solo quedan ${formatMonto(elegido.restante)} por devolver con este método.`,
      });
      return;
    }

    try {
      const dev = await crearMutation.mutateAsync({
        cobroId: cobro.id,
        metodoPagoId: elegido.metodoPagoId,
        monedaId: elegido.monedaId,
        monto: values.monto,
        motivo: values.motivo.trim(),
      });
      toast.success(`Devolución ${dev.numero} registrada.`);
      reset({ pago: "", monto: undefined, motivo: "" });
      onSuccessCallback?.();
    } catch (error: unknown) {
      toast.error(getApiErrorMessage(error));
    }
  };

  const onAnular = async (id: number) => {
    try {
      await anularMutation.mutateAsync({
        id,
        data: { motivo: motivoAnulacion.trim() },
      });
      toast.success("Devolución anulada.");
      setAnulandoId(null);
      setMotivoAnulacion("");
      onSuccessCallback?.();
    } catch (error: unknown) {
      toast.error(getApiErrorMessage(error));
    }
  };

  const hayPorDevolver = pagos.some((p) => p.restante > 0);

  return (
    <Dialog open={open} onOpenChange={cerrar}>
      <DialogContent className="sm:max-w-[520px] max-h-[90dvh] overflow-y-auto">
        <DialogHeader>
          <div className="flex items-center gap-2">
            <Undo2 className="h-5 w-5" />
            <DialogTitle>Devolución del cobro N° {cobro.numero}</DialogTitle>
          </div>
          <DialogDescription className="pt-1 text-xs">
            El dinero sale de su turno de caja abierto, no del turno donde se cobró. Se devuelve por la
            misma forma de pago con que se cobró, hasta el monto pagado.
          </DialogDescription>
        </DialogHeader>

        {hayPorDevolver ? (
          <form onSubmit={handleSubmit(onSubmit)} className="space-y-3 py-1">
            <div className="space-y-1.5">
              <Label className="font-medium text-xs">
                Forma de pago <span className="text-destructive">*</span>
              </Label>
              <Select
                value={pagoSeleccionado}
                onValueChange={(val) =>
                  setValue("pago", val ?? "", { shouldValidate: true })
                }
              >
                <SelectTrigger className="h-9 text-xs bg-background">
                  <SelectValue placeholder="Seleccione la forma de pago">
                    {pago ? pago.etiqueta : "Seleccione la forma de pago"}
                  </SelectValue>
                </SelectTrigger>
                <SelectContent>
                  {pagos
                    .filter((p) => p.restante > 0)
                    .map((p) => (
                      <SelectItem key={p.key} value={p.key} className="text-xs">
                        {p.etiqueta} — por devolver {formatMonto(p.restante)}
                      </SelectItem>
                    ))}
                </SelectContent>
              </Select>
              {errors.pago && (
                <p className="text-xs text-destructive">{errors.pago.message}</p>
              )}
            </div>

            <div className="space-y-1.5">
              <Label htmlFor="monto-devolucion" className="font-medium text-xs">
                Monto a devolver{pago ? ` (máx. ${formatMonto(pago.restante)})` : ""}{" "}
                <span className="text-destructive">*</span>
              </Label>
              <Input
                id="monto-devolucion"
                type="number"
                step="0.01"
                min="0"
                className="h-9 text-xs bg-background"
                {...register("monto", { valueAsNumber: true })}
                disabled={crearMutation.isPending}
              />
              {errors.monto && (
                <p className="text-xs text-destructive">{errors.monto.message}</p>
              )}
            </div>

            <div className="space-y-1.5">
              <Label htmlFor="motivo-devolucion" className="font-medium text-xs">
                Motivo <span className="text-destructive">*</span>
              </Label>
              <Textarea
                id="motivo-devolucion"
                placeholder="Ej: Servicio no prestado, cobro duplicado..."
                className="min-h-[70px] text-xs resize-none bg-background"
                {...register("motivo")}
                disabled={crearMutation.isPending}
              />
              {errors.motivo && (
                <p className="text-xs text-destructive">{errors.motivo.message}</p>
              )}
            </div>

            <DialogFooter className="pt-2 gap-2 sm:gap-0">
              <Button
                type="button"
                variant="outline"
                onClick={() => cerrar(false)}
                className="h-9 text-xs cursor-pointer"
              >
                Cerrar
              </Button>
              <Button
                type="submit"
                disabled={crearMutation.isPending}
                className="h-9 gap-2 text-xs cursor-pointer"
              >
                {crearMutation.isPending && <Loader2 className="h-4 w-4 animate-spin" />}
                Registrar devolución
              </Button>
            </DialogFooter>
          </form>
        ) : (
          <p className="text-xs text-muted-foreground py-1">
            Este cobro ya no tiene monto por devolver.
          </p>
        )}

        {devoluciones.length > 0 && (
          <div className="space-y-2 border-t border-border/50 pt-3">
            <p className="text-xs font-semibold">Devoluciones de este cobro</p>
            {devoluciones.map((d) => (
              <div
                key={d.id}
                className="rounded-lg border border-border/60 p-2.5 text-xs space-y-1"
              >
                <div className="flex items-center justify-between gap-2">
                  <span className="font-mono font-semibold">{d.numero}</span>
                  <span className={d.activo ? "font-semibold" : "line-through text-muted-foreground"}>
                    {d.moneda?.simbolo ?? ""} {formatMonto(d.monto)}
                  </span>
                </div>
                <p className="text-muted-foreground">
                  {formatFecha(d.fechaHora)} · {d.metodoPago?.nombre} · {d.motivo}
                </p>
                {!d.activo && (
                  <p className="text-rose-600 dark:text-rose-400">
                    Anulada: {d.motivoAnulacion}
                  </p>
                )}
                {d.activo &&
                  (anulandoId === d.id ? (
                    <div className="space-y-2 pt-1">
                      <Textarea
                        placeholder="Motivo de la anulación..."
                        value={motivoAnulacion}
                        onChange={(e) => setMotivoAnulacion(e.target.value)}
                        className="min-h-[56px] text-xs resize-none bg-background"
                        disabled={anularMutation.isPending}
                      />
                      <div className="flex gap-2 justify-end">
                        <Button
                          type="button"
                          variant="outline"
                          size="sm"
                          className="h-8 text-xs cursor-pointer"
                          onClick={() => {
                            setAnulandoId(null);
                            setMotivoAnulacion("");
                          }}
                        >
                          Cancelar
                        </Button>
                        <Button
                          type="button"
                          variant="destructive"
                          size="sm"
                          className="h-8 text-xs gap-1.5 cursor-pointer"
                          disabled={
                            anularMutation.isPending || motivoAnulacion.trim().length < 3
                          }
                          onClick={() => void onAnular(d.id)}
                        >
                          {anularMutation.isPending && (
                            <Loader2 className="h-3.5 w-3.5 animate-spin" />
                          )}
                          Confirmar anulación
                        </Button>
                      </div>
                    </div>
                  ) : (
                    <Button
                      type="button"
                      variant="ghost"
                      size="sm"
                      className="h-7 px-2 text-xs text-rose-600 gap-1.5 cursor-pointer"
                      onClick={() => setAnulandoId(d.id)}
                    >
                      <Ban className="size-3.5" />
                      Anular devolución
                    </Button>
                  ))}
              </div>
            ))}
          </div>
        )}
      </DialogContent>
    </Dialog>
  );
}
