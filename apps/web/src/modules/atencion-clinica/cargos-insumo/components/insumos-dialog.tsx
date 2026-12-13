"use client";

import * as React from "react";
import { useFieldArray, useForm, useWatch } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { Ban, PackagePlus, Send, Trash2 } from "lucide-react";
import { toast } from "sonner";
import { FormDialog } from "@/components/shared";
import { Autocomplete } from "@/components/ui/autocomplete";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { useDebounce } from "@/hooks/use-debounce";
import { getApiErrorMessage } from "@/lib/api/api-error";
import { formatCurrency } from "@/lib/utils";
import { FieldError } from "../../internacion/components/internacion-dialogs";
import { formatDatetime } from "../../shared/format";
import {
  useAnularCargoInsumo,
  useCargosInsumo,
  useEnviarCargoACaja,
  useRegistrarCargoInsumo,
  useStockInsumos,
} from "../hooks/use-cargos-insumo";
import {
  cargoInsumoSchema,
  insumosAPayload,
  totalInsumos,
  type CargoInsumoFormValues,
} from "../schemas/cargo-insumo.schema";
import { ESTADOS_CARGO_INSUMO, type CargoInsumoResponse, type OrigenInsumo } from "../types/cargo-insumo.types";

interface InsumosDialogProps {
  readonly open: boolean;
  readonly onOpenChange: (open: boolean) => void;
  readonly origen: OrigenInsumo;
  readonly origenId: number;
  readonly titulo: string;
  /** Solo se pueden registrar insumos mientras la atención/internación sigue abierta. */
  readonly puedeRegistrar: boolean;
}

function CargoRegistrado({ cargo }: { readonly cargo: CargoInsumoResponse }) {
  const enviar = useEnviarCargoACaja();
  const anular = useAnularCargoInsumo();
  const [anulando, setAnulando] = React.useState(false);
  const [motivo, setMotivo] = React.useState("");
  const sinCobro = cargo.estado === "pendienteCobro" && !cargo.comprobanteCobro;

  const run = async (fn: () => Promise<unknown>, ok: string) => {
    try {
      await fn();
      toast.success(ok);
      setAnulando(false);
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  };

  return (
    <div className="rounded-lg border border-border/70 p-2.5 space-y-1.5">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="text-xs">
          <span className="font-mono font-semibold">{cargo.numero}</span>
          <span className="text-muted-foreground"> · {formatDatetime(cargo.fecha)}</span>
        </div>
        <div className="flex items-center gap-2">
          <Badge variant="outline" className="text-[10px]">{ESTADOS_CARGO_INSUMO[cargo.estado]}</Badge>
          <span className="text-xs font-bold">{formatCurrency(cargo.total)}</span>
        </div>
      </div>
      <ul className="text-[11px] text-muted-foreground">
        {cargo.detalles.map((d) => (
          <li key={d.id}>
            {d.cantidad} × {d.productoNombre} · {formatCurrency(d.precioUnitario)}
          </li>
        ))}
      </ul>
      {sinCobro && (
        <p className="text-[11px] text-amber-600">Sin cobro en Caja: no había un turno abierto al registrarlo.</p>
      )}
      {cargo.estado === "pendienteCobro" && (
        <div className="flex flex-wrap items-center gap-1.5 pt-1">
          {sinCobro && (
            <Button
              type="button"
              size="sm"
              variant="outline"
              className="h-7 px-2 text-xs gap-1"
              disabled={enviar.isPending}
              onClick={() => run(() => enviar.mutateAsync(cargo.id), "Cobro generado en Caja.")}
            >
              <Send className="size-3.5" />
              Enviar a caja
            </Button>
          )}
          {!anulando ? (
            <Button type="button" size="sm" variant="ghost" className="h-7 px-2 text-xs gap-1" onClick={() => setAnulando(true)}>
              <Ban className="size-3.5" />
              Anular
            </Button>
          ) : (
            <div className="flex flex-1 items-center gap-1.5">
              <Input
                value={motivo}
                onChange={(e) => setMotivo(e.target.value)}
                placeholder="Motivo de anulación"
                className="h-7 text-xs"
              />
              <Button
                type="button"
                size="sm"
                variant="destructive"
                className="h-7 px-2 text-xs"
                disabled={!motivo.trim() || anular.isPending}
                onClick={() => run(() => anular.mutateAsync({ id: cargo.id, motivo: motivo.trim() }), "Cargo anulado y stock devuelto.")}
              >
                Confirmar
              </Button>
            </div>
          )}
        </div>
      )}
      {cargo.estado === "anulado" && cargo.motivoAnulacion && (
        <p className="text-[11px] text-muted-foreground">Motivo: {cargo.motivoAnulacion}</p>
      )}
    </div>
  );
}

export function InsumosDialog({ open, onOpenChange, origen, origenId, titulo, puedeRegistrar }: InsumosDialogProps) {
  const registrar = useRegistrarCargoInsumo(origen, origenId);
  const { data: cargos = [] } = useCargosInsumo(origen, origenId);

  const [search, setSearch] = React.useState("");
  const debounced = useDebounce(search, 300);
  const [pickerKey, setPickerKey] = React.useState(0);
  const { data: stock = [], isLoading: cargandoStock } = useStockInsumos(origen, debounced || undefined);

  const {
    control,
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<CargoInsumoFormValues>({
    resolver: zodResolver(cargoInsumoSchema),
    defaultValues: { insumos: [] },
  });
  const { fields, append, remove } = useFieldArray({ control, name: "insumos" });
  const filas = useWatch({ control, name: "insumos" });
  const total = React.useMemo(() => totalInsumos(filas ?? []), [filas]);

  React.useEffect(() => {
    if (open) reset({ insumos: [] });
  }, [open, reset]);

  const opciones = React.useMemo(
    () =>
      stock
        .filter((s) => s.stockDisponible > 0)
        .map((s) => ({
          value: String(s.productoId),
          label: s.nombre,
          description: `${s.codigo} · Stock ${s.stockDisponible}${s.unidadMedida ? ` ${s.unidadMedida}` : ""} · ${formatCurrency(s.precioReferencial)}`,
        })),
    [stock]
  );

  const agregar = (valor: string) => {
    const producto = stock.find((s) => String(s.productoId) === valor);
    if (!producto) return;
    if (fields.some((f) => f.productoId === producto.productoId)) {
      toast.info(`${producto.nombre} ya está en la lista.`);
    } else {
      append({
        productoId: producto.productoId,
        nombre: producto.nombre,
        stock: producto.stockDisponible,
        cantidad: "1",
        precioUnitario: String(producto.precioReferencial),
      });
    }
    setSearch("");
    setPickerKey((k) => k + 1);
  };

  const onSubmit = handleSubmit(async (values) => {
    try {
      const r = await registrar.mutateAsync({ detalles: insumosAPayload(values.insumos) });
      toast.success(
        r.comprobanteCobro
          ? `Insumos registrados. Cobro ${r.comprobanteCobro} pendiente en Caja.`
          : "Insumos registrados. No hay turno de caja abierto: envíelos a caja después."
      );
      reset({ insumos: [] });
    } catch (error) {
      toast.error(getApiErrorMessage(error));
    }
  });

  const erroresInsumos = errors.insumos as { message?: string } | undefined;

  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title="Insumos utilizados"
      description={titulo}
      icon={PackagePlus}
      size="2xl"
      onSubmit={puedeRegistrar ? onSubmit : undefined}
      isSubmitting={registrar.isPending}
      submitLabel="Registrar insumos"
      showFooter={puedeRegistrar}
    >
      <div className="space-y-4">
        {puedeRegistrar && (
          <div className="space-y-2">
            <Label>
              Agregar insumo <span className="text-destructive">*</span>
            </Label>
            <Autocomplete
              key={pickerKey}
              value=""
              onValueChange={agregar}
              options={opciones}
              isLoading={cargandoStock}
              onSearchChange={setSearch}
              placeholder="Buscar insumo por nombre o código..."
              emptyText="Sin insumos con stock"
            />

            {fields.length > 0 && (
              <div className="space-y-1.5">
                {fields.map((f, i) => (
                  <div key={f.id} className="grid grid-cols-[1fr_5rem_6rem_2rem] items-start gap-2 rounded-lg border border-border/70 p-2">
                    <div className="min-w-0">
                      <p className="truncate text-xs font-semibold">{f.nombre}</p>
                      <p className="text-[11px] text-muted-foreground">Stock {f.stock}</p>
                    </div>
                    <div>
                      <Input
                        type="number"
                        step="any"
                        min={0}
                        aria-label="Cantidad"
                        className="h-8 text-xs"
                        {...register(`insumos.${i}.cantidad` as const)}
                      />
                      <FieldError message={errors.insumos?.[i]?.cantidad?.message} />
                    </div>
                    <div>
                      <Input
                        type="number"
                        step="0.01"
                        min={0}
                        aria-label="Precio unitario"
                        className="h-8 text-xs"
                        {...register(`insumos.${i}.precioUnitario` as const)}
                      />
                      <FieldError message={errors.insumos?.[i]?.precioUnitario?.message} />
                    </div>
                    <Button type="button" size="icon" variant="ghost" className="size-8" onClick={() => remove(i)} aria-label="Quitar">
                      <Trash2 className="size-3.5" />
                    </Button>
                  </div>
                ))}
                <p className="text-right text-xs font-bold">Total: {formatCurrency(total)}</p>
              </div>
            )}
            <FieldError message={erroresInsumos?.message} />
            <p className="text-[11px] text-muted-foreground">
              El stock se descuenta al registrar y el importe queda pendiente de cobro en Caja.
            </p>
          </div>
        )}

        <div className="space-y-2">
          <p className="text-xs font-bold uppercase tracking-wider text-muted-foreground">Registrados</p>
          {cargos.length === 0 ? (
            <p className="text-xs text-muted-foreground">Todavía no se registraron insumos.</p>
          ) : (
            cargos.map((c) => <CargoRegistrado key={c.id} cargo={c} />)
          )}
        </div>
      </div>
    </FormDialog>
  );
}
